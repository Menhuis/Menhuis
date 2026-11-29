using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling
{
    /// <summary>How the Moods tab groups a thought.</summary>
    public enum IsekaiMoodKind { Event, Ongoing, Opinion, Trait }

    /// <summary>
    /// The Moods settings tab: which Isekai mood thoughts a playthrough keeps, and how
    /// strong they are (players: "the overshadowed one should not exist", "the ones for
    /// points not spent are a bit obnoxious"; the answer was a tab to toggle each one).
    ///
    /// It covers every ThoughtDef loaded by the Isekai mods, this one and its add-ons,
    /// found by the mod that loaded it, so a mood added later appears in the tab on its own.
    ///
    /// A thought that is off is refused at ThoughtUtility.CanGetThought, the check the game
    /// makes before it creates a situational thought, an opinion or a memory (1.6 and 1.7),
    /// so no worker needs to know about the tab. That check only runs at creation: a
    /// situational thought already cached keeps being recalculated without it, so turning
    /// a mood off also clears the pawns' situational caches and drops the memories of it
    /// (Apply, and again on game load).
    ///
    /// Strength scales the defs' own stage values (kept from load), so the mood tab, the
    /// opinion breakdown and the mood itself all read the scaled number.
    /// </summary>
    public static class IsekaiMoodGate
    {
        private static readonly HashSet<string> OurPackages = new HashSet<string>
        {
            "jellycreative.isekaileveling",
            "poupun.isekaicreaturesaddon",
            "poupun.isekaidungeonsaddon",
            "poupun.guildfactionaddon",
        };

        /// <summary>
        /// Moods that belong to a trait (its drawback or its flavour) rather than to the RPG
        /// mood system. The main switch never had them and still leaves them alone: turning
        /// it off must not quietly delete a trait's drawback. Their own switch turns them off.
        /// </summary>
        private static readonly HashSet<string> TraitMoods = new HashSet<string>
        {
            "Isekai_AntagonistPresence",
            "Isekai_SummonedHeroDisplacement",
            "Isekai_LuckyMood",
            "Isekai_CursedMood",
            "Isekai_TouchedByDeath",
            "IsekaiDungeons_Angelic",
        };

        private static List<ThoughtDef> all;
        private static readonly Dictionary<ThoughtDef, float[]> baseMood = new Dictionary<ThoughtDef, float[]>();
        private static readonly Dictionary<ThoughtDef, float[]> baseOpinion = new Dictionary<ThoughtDef, float[]>();
        private static readonly HashSet<ThoughtDef> blocked = new HashSet<ThoughtDef>();
        private static bool anyBlocked;

        /// <summary>Every Isekai mood thought, in load order.</summary>
        public static List<ThoughtDef> All
        {
            get
            {
                if (all == null) Build();
                return all;
            }
        }

        /// <summary>The gate itself. One bool when nothing is off, which is the default.</summary>
        public static bool Blocks(ThoughtDef def) => anyBlocked && def != null && blocked.Contains(def);

        public static bool IsTraitMood(ThoughtDef def) => def != null && TraitMoods.Contains(def.defName);

        public static IsekaiMoodKind KindOf(ThoughtDef def)
        {
            if (IsTraitMood(def)) return IsekaiMoodKind.Trait;
            if (def.IsSocial) return IsekaiMoodKind.Opinion;
            if (def.IsMemory) return IsekaiMoodKind.Event;
            return IsekaiMoodKind.Ongoing;
        }

        /// <summary>+1 for a good mood or opinion, -1 for a bad one, from the values as shipped.</summary>
        public static int Polarity(ThoughtDef def)
        {
            if (all == null) Build();
            float sum = 0f;
            if (baseMood.TryGetValue(def, out float[] mood))
                for (int i = 0; i < mood.Length; i++) sum += mood[i];
            if (sum == 0f && baseOpinion.TryGetValue(def, out float[] opinion))
                for (int i = 0; i < opinion.Length; i++) sum += opinion[i];
            return sum > 0f ? 1 : (sum < 0f ? -1 : 0);
        }

        private static void Build()
        {
            all = new List<ThoughtDef>();
            List<ThoughtDef> defs = DefDatabase<ThoughtDef>.AllDefsListForReading;
            for (int d = 0; d < defs.Count; d++)
            {
                ThoughtDef def = defs[d];
                string id = def.modContentPack?.PackageIdPlayerFacing;
                if (id == null || !OurPackages.Contains(id.ToLowerInvariant())) continue;
                if (def.stages == null || def.stages.Count == 0) continue;

                var mood = new float[def.stages.Count];
                var opinion = new float[def.stages.Count];
                for (int i = 0; i < def.stages.Count; i++)
                {
                    ThoughtStage stage = def.stages[i];
                    if (stage == null) continue;
                    mood[i] = stage.baseMoodEffect;
                    opinion[i] = stage.baseOpinionOffset;
                }
                baseMood[def] = mood;
                baseOpinion[def] = opinion;
                all.Add(def);
            }
        }

        /// <summary>
        /// Reads the settings into the gate and the defs. At startup, when the settings window
        /// closes, and (with refreshPawns) clears what pawns already carry of a mood now off.
        /// </summary>
        public static void Apply(bool refreshPawns)
        {
            IsekaiSettings settings = IsekaiMod.Settings;
            if (settings == null) return;
            if (all == null) Build();

            var disabled = new HashSet<string>(settings.DisabledMoodThoughts ?? new List<string>());
            bool master = settings.EnableIsekaiMoodThoughts;
            float good = Mathf.Clamp(settings.GoodMoodStrength, 0f, 2f);
            float bad = Mathf.Clamp(settings.BadMoodStrength, 0f, 2f);

            var before = new HashSet<ThoughtDef>(blocked);
            blocked.Clear();
            for (int d = 0; d < all.Count; d++)
            {
                ThoughtDef def = all[d];
                int polarity = Polarity(def);

                // A strength of zero is the same as off: a thought worth 0 would still sit
                // in the mood list, saying nothing.
                bool off = disabled.Contains(def.defName)
                           || (!master && !IsTraitMood(def))
                           || (polarity > 0 && good <= 0f)
                           || (polarity < 0 && bad <= 0f);
                if (off) blocked.Add(def);

                float[] mood = baseMood[def];
                float[] opinion = baseOpinion[def];
                for (int i = 0; i < def.stages.Count; i++)
                {
                    ThoughtStage stage = def.stages[i];
                    if (stage == null) continue;
                    stage.baseMoodEffect = mood[i] * (mood[i] >= 0f ? good : bad);
                    stage.baseOpinionOffset = opinion[i] * (opinion[i] >= 0f ? good : bad);
                }
            }
            anyBlocked = blocked.Count > 0;

            if (refreshPawns && !blocked.SetEquals(before))
                ClearFromPawns(alreadyOff: before);
        }

        /// <summary>After a load: drop memories of moods that are off (they were saved with the game).</summary>
        public static void OnGameLoaded()
        {
            if (anyBlocked) ClearFromPawns(alreadyOff: null);
        }

        /// <summary>alreadyOff: moods that were off before, whose memories cannot have been gained since.</summary>
        private static void ClearFromPawns(HashSet<ThoughtDef> alreadyOff)
        {
            if (Current.ProgramState != ProgramState.Playing) return;
            try
            {
                List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive;
                for (int p = 0; p < pawns.Count; p++)
                {
                    ThoughtHandler thoughts = pawns[p]?.needs?.mood?.thoughts;
                    if (thoughts == null) continue;

                    // Cached situational thoughts and opinions are recalculated without asking
                    // CanGetThought again; emptying the cache makes the game ask.
                    thoughts.situational?.Notify_SituationalThoughtsDirty();

                    foreach (ThoughtDef def in blocked)
                    {
                        if (!def.IsMemory) continue;
                        if (alreadyOff != null && alreadyOff.Contains(def)) continue;
                        thoughts.memories?.RemoveMemoriesOfDef(def);
                    }
                }
            }
            catch (System.Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Could not clear switched-off moods from pawns: {ex.Message}");
            }
        }

        // ────────────────────── Moods tab text ──────────────────────

        /// <summary>The thought's name as the mood tab shows it.</summary>
        public static string Label(ThoughtDef def)
        {
            if (!def.label.NullOrEmpty()) return def.label.CapitalizeFirst();
            for (int i = 0; i < def.stages.Count; i++)
                if (def.stages[i] != null && !def.stages[i].label.NullOrEmpty())
                    return def.stages[i].label.CapitalizeFirst();
            return def.defName;
        }

        /// <summary>
        /// "+5", "-8 to -16", "+8 to +25 opinion": what the thought is worth at the given
        /// strengths, worked out from the values as shipped so the tab follows its sliders
        /// before they are applied.
        /// </summary>
        public static string ValueText(ThoughtDef def, float good, float bad)
        {
            if (all == null) Build();
            bool social = def.IsSocial;
            float[] values;
            if (!(social ? baseOpinion : baseMood).TryGetValue(def, out values)) return "";
            good = Mathf.Clamp(good, 0f, 2f);
            bad = Mathf.Clamp(bad, 0f, 2f);

            float? first = null, last = null;
            for (int i = 0; i < def.stages.Count && i < values.Length; i++)
            {
                if (def.stages[i] == null) continue;
                float v = values[i] * (values[i] >= 0f ? good : bad);
                if (first == null) first = v;
                last = v;
            }
            if (first == null) return "";

            string text = Mathf.Approximately(first.Value, last.Value)
                ? Signed(first.Value)
                : "Isekai_Moods_Range".Translate(Signed(first.Value), Signed(last.Value)).ToString();
            return social ? "Isekai_Moods_OpinionValue".Translate(text).ToString() : text;
        }

        private static string Signed(float v) => (v > 0f ? "+" : "") + v.ToString("0.#");

        /// <summary>When it applies (or how long it lasts), then the thought's own words.</summary>
        public static string Tooltip(ThoughtDef def)
        {
            var sb = new StringBuilder();
            string whenKey = "Isekai_MoodWhen_" + def.defName;
            if (whenKey.CanTranslate())
                sb.AppendLine(whenKey.Translate());
            else if (def.IsMemory && def.durationDays > 0f)
                sb.AppendLine("Isekai_Moods_Lasts".Translate(def.durationDays.ToString("0.##")));

            string desc = null;
            for (int i = 0; i < def.stages.Count && desc.NullOrEmpty(); i++)
                desc = def.stages[i]?.description;
            if (desc.NullOrEmpty()) desc = def.description;
            if (!desc.NullOrEmpty())
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(desc.Replace("{0}", "Isekai_Moods_Someone".Translate()));
            }
            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>Settings into the defs once they are loaded.</summary>
    [StaticConstructorOnStartup]
    public static class IsekaiMoodGateStartup
    {
        static IsekaiMoodGateStartup()
        {
            try
            {
                IsekaiMoodGate.Apply(refreshPawns: false);
            }
            catch (System.Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Mood settings could not be applied: {ex.Message}");
            }
        }
    }

    /// <summary>The one place the game asks whether a pawn may have a thought.</summary>
    [HarmonyPatch(typeof(ThoughtUtility), nameof(ThoughtUtility.CanGetThought))]
    public static class Patch_IsekaiMoodGate
    {
        [HarmonyPostfix]
        public static void Postfix(ThoughtDef def, ref bool __result)
        {
            if (__result && IsekaiMoodGate.Blocks(def)) __result = false;
        }
    }
}
