using System.Collections.Generic;
using RimWorld;
using Verse;
using IsekaiLeveling.MobRanking;

namespace IsekaiLeveling
{
    /// <summary>
    /// Central entry point for every Isekai event-driven mood thought.
    ///
    /// All call sites are one line — <c>IsekaiMoods.Gain(pawn, IsekaiMoods.LevelUp)</c> — and every
    /// guard lives here: null pawn, no mood need (animals/mechs), dead pawns, missing def, and the
    /// master settings toggle. Def lookups are cached so this is safe to call from event paths.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class IsekaiMoods
    {
        // ── Progression ──
        public const string LevelUp = "Isekai_LevelUp";
        public const string RankUp = "Isekai_RankUp";                 // staged: stage = (int)MobRankTier
        public const string NodeUnlocked = "Isekai_NodeUnlocked";
        public const string PathFound = "Isekai_PathFound";
        public const string StarTouched = "Isekai_StarTouched";
        public const string ApexReached = "Isekai_ApexReached";
        public const string NationAscended = "Isekai_NationAscended";

        // ── Combat ──
        public const string GiantSlayer = "Isekai_GiantSlayer";       // staged: 0..2 by rank gap
        public const string SlewElite = "Isekai_SlewElite";
        public const string BossSlain = "Isekai_BossSlain";
        public const string FirstBlood = "Isekai_FirstBlood";
        public const string Humiliated = "Isekai_Humiliated";
        public const string Outclassed = "Isekai_Outclassed";
        public const string CrushingPresence = "Isekai_CrushingPresence";
        public const string BrokenWill = "Isekai_BrokenWill";

        // ── Forge / gear ──
        public const string ForgeSuccess = "Isekai_ForgeSuccess";     // staged: 0..2 by refine level
        public const string ForgeDestroyed = "Isekai_ForgeDestroyed";
        public const string ForgeDowngrade = "Isekai_ForgeDowngrade";
        public const string RuneSocketed = "Isekai_RuneSocketed";
        public const string RuneShattered = "Isekai_RuneShattered";
        public const string WeaponMastery = "Isekai_WeaponMastery";

        // ── Quests ──
        public const string QuestComplete = "Isekai_QuestComplete";   // staged: 0..2 by quest rank
        public const string QuestFailed = "Isekai_QuestFailed";
        public const string BountyClaimed = "Isekai_BountyClaimed";

        // ── Colony ──
        public const string LegendFallen = "Isekai_LegendFallen";     // staged: 0 = B/A, 1 = S+

        private static readonly Dictionary<string, ThoughtDef> DefCache = new Dictionary<string, ThoughtDef>();

        private static ThoughtDef GetDef(string defName)
        {
            if (DefCache.TryGetValue(defName, out var def)) return def;
            def = DefDatabase<ThoughtDef>.GetNamedSilentFail(defName);
            if (def == null)
                Log.WarningOnce($"[Isekai] Mood thought def not found: '{defName}'", defName.GetHashCode());
            DefCache[defName] = def;
            return def;
        }

        /// <summary>True if this pawn can actually hold a mood thought.</summary>
        private static bool CanFeel(Pawn pawn)
        {
            if (!IsekaiLevelingSettings.enableIsekaiMoodThoughts) return false;
            if (pawn == null || pawn.Dead) return false;
            if (pawn.needs?.mood?.thoughts?.memories == null) return false;
            return true;
        }

        /// <summary>Adds an event mood memory to a pawn. Safe to call on anything.</summary>
        public static void Gain(Pawn pawn, string defName, int stage = 0)
        {
            try
            {
                if (!CanFeel(pawn)) return;
                ThoughtDef def = GetDef(defName);
                if (def == null) return;

                // Clamp so a bad stage index can never throw at runtime.
                int maxStage = (def.stages?.Count ?? 1) - 1;
                if (maxStage < 0) return;
                if (stage < 0) stage = 0;
                else if (stage > maxStage) stage = maxStage;

                Thought_Memory memory = (Thought_Memory)ThoughtMaker.MakeThought(def, stage);
                pawn.needs.mood.thoughts.memories.TryGainMemory(memory);
            }
            catch (System.Exception e)
            {
                Log.WarningOnce($"[Isekai] Failed to apply mood '{defName}': {e.Message}", defName.GetHashCode() ^ 71);
            }
        }

        /// <summary>
        /// Applies a mood memory to every player colonist on a map (shared colony events —
        /// world boss slain, a legend dying). Pass null map to hit all player colonists everywhere.
        /// </summary>
        public static void GainColonyWide(Map map, string defName, int stage = 0, Pawn except = null)
        {
            try
            {
                if (!IsekaiLevelingSettings.enableIsekaiMoodThoughts) return;

                List<Pawn> pool = map != null
                    ? map.mapPawns.FreeColonistsSpawned
                    : PawnsFinder.AllMaps_FreeColonists;
                if (pool == null) return;

                for (int i = 0; i < pool.Count; i++)
                {
                    Pawn p = pool[i];
                    if (p == null || p == except) continue;
                    Gain(p, defName, stage);
                }
            }
            catch (System.Exception e)
            {
                Log.WarningOnce($"[Isekai] Colony-wide mood '{defName}' failed: {e.Message}", defName.GetHashCode() ^ 913);
            }
        }

        // ────────────────────── Convenience wrappers ──────────────────────

        /// <summary>Rank-up thought, staged by the rank reached.</summary>
        public static void GainRankUp(Pawn pawn, MobRankTier newRank)
        {
            Gain(pawn, RankUp, (int)newRank);
            if (newRank >= MobRankTier.SSS)
                Gain(pawn, ApexReached);

            // Reaching Nation is a colony event, not a personal one: everyone lives with
            // the fact that one of them is now measured against armies.
            if (newRank >= MobRankTier.Nation)
                GainColonyWide(pawn.MapHeld, NationAscended, 0, except: pawn);
        }

        /// <summary>Killed something above your rank — stage scales with the gap.</summary>
        public static void GainGiantSlayer(Pawn killer, int rankGap)
        {
            if (rankGap <= 0) return;
            int stage = rankGap >= 3 ? 2 : (rankGap == 2 ? 1 : 0);
            Gain(killer, GiantSlayer, stage);
        }

        /// <summary>
        /// Death of a notable colonist — colony-wide, scaled by their rank. Pass the map
        /// captured BEFORE the kill: Pawn.Kill despawns the pawn, so MapHeld is null by the
        /// time this runs and the thought would silently reach nobody.
        /// </summary>
        public static void GainLegendFallen(Pawn deceased, Map preKillMap = null)
        {
            if (deceased == null) return;
            var comp = IsekaiComponent.GetCached(deceased);
            if (comp == null) return;
            MobRankTier rank = comp.GetRank();
            if (rank < MobRankTier.B) return;              // ordinary pawns use vanilla death thoughts
            int stage = rank >= MobRankTier.S ? 1 : 0;
            GainColonyWide(preKillMap ?? deceased.MapHeld, LegendFallen, stage, except: deceased);
        }
    }
}
