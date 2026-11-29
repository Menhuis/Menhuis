using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using IsekaiLeveling.SkillTree;

namespace IsekaiLeveling.CharacterForge
{
    /// <summary>
    /// The dev panel: edit a LIVE character's Isekai layer through the forge.
    ///
    /// DELIBERATELY NOT the whole spec. The spec system underneath handles identity,
    /// appearance, backstories, gear and the rest, but this window is the day-to-day
    /// editor for stats, level and constellation, so that is all it shows. Identity and
    /// appearance authoring stays available through the API and XML defs.
    ///
    /// The window is still a thin skin over the API: it captures the pawn on open, stages
    /// edits, and Apply hands a spec to <see cref="IsekaiCharacterForge.Apply"/> — the
    /// same call an addon makes, so the panel doubles as the API's test bench.
    ///
    /// Edits are STAGED: nothing touches the pawn until Apply.
    /// </summary>
    public class Window_CharacterForge : Window
    {
        private readonly Pawn pawn;
        private readonly IsekaiCharacterSpec captured;

        private string bufStr, bufDex, bufVit, bufInt, bufWis, bufCha, bufLevel, bufSilver;
        private int valStr, valDex, valVit, valInt, valWis, valCha, valLevel, valSilver;

        /// <summary>
        /// OFF by default: an existing pawn's level is an earned fact, and silently
        /// recomputing it from edited stats surprised more than it helped. Turn it on and
        /// the level follows the allocation the way an organic pawn's does.
        /// </summary>
        private bool deriveLevel = false;

        /// <summary>
        /// The inverse tool: type a level and the six stats rescale to that level's point
        /// budget while KEEPING the build's proportions, so "make this pawn level 300"
        /// does not also mean "flatten them into an even spread".
        /// </summary>
        private bool statsFromLevel = false;

        private bool lockOnApply = true;

        private List<string> treeClasses;
        private int treeIndex;

        private Vector2 scroll;

        private static Dictionary<string, string> nodeLabels;

        public override Vector2 InitialSize => new Vector2(560f, 640f);

        public Window_CharacterForge(Pawn pawn)
        {
            this.pawn = pawn;
            doCloseX = true;
            draggable = true;
            absorbInputAroundWindow = false;
            forcePause = false;

            captured = IsekaiCharacterForge.Capture(pawn) ?? new IsekaiCharacterSpec();

            valStr = captured.strength ?? 5; valDex = captured.dexterity ?? 5; valVit = captured.vitality ?? 5;
            valInt = captured.intelligence ?? 5; valWis = captured.wisdom ?? 5; valCha = captured.charisma ?? 5;
            valLevel = captured.level ?? 1;
            valSilver = 0;
            RefreshBuffers();
            bufSilver = "0";

            treeClasses = new List<string> { "" };
            treeClasses.AddRange(DefDatabase<PassiveTreeDef>.AllDefsListForReading
                .Select(t => t.treeClass).Where(c => !string.IsNullOrEmpty(c)).Distinct().OrderBy(c => c));
            treeIndex = Mathf.Max(0, treeClasses.IndexOf(captured.constellation ?? ""));

            lockOnApply = IsekaiCharacterForge.IsLocked(pawn) || lockOnApply;
        }

        private void RefreshBuffers()
        {
            bufStr = valStr.ToString(); bufDex = valDex.ToString(); bufVit = valVit.ToString();
            bufInt = valInt.ToString(); bufWis = valWis.ToString(); bufCha = valCha.ToString();
            bufLevel = valLevel.ToString();
        }

        private static Dictionary<string, string> NodeLabels
        {
            get
            {
                if (nodeLabels == null)
                {
                    nodeLabels = new Dictionary<string, string>();
                    foreach (var tree in DefDatabase<PassiveTreeDef>.AllDefsListForReading)
                    {
                        if (tree.nodes == null) continue;
                        foreach (var node in tree.nodes)
                            if (node?.nodeId != null && !nodeLabels.ContainsKey(node.nodeId))
                                nodeLabels[node.nodeId] = node.label ?? node.nodeId;
                    }
                }
                return nodeLabels;
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width - 110f, 30f),
                $"Character Forge: {pawn.LabelShortCap}");
            Text.Font = GameFont.Small;

            Rect portrait = new Rect(inRect.width - 100f, 0f, 100f, 100f);
            GUI.DrawTexture(portrait, PortraitsCache.Get(pawn, new Vector2(100f, 100f), Rot4.South));

            string status = IsekaiCharacterForge.IsLocked(pawn)
                ? "LOCKED — automatic systems stand down"
                : "unlocked — generators may rewrite this pawn";
            GUI.color = IsekaiCharacterForge.IsLocked(pawn)
                ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 0.6f, 0.6f);
            Widgets.Label(new Rect(0f, 30f, inRect.width - 110f, 22f), status);
            GUI.color = Color.white;

            List<string> nodes = IsekaiComponent.GetCached(pawn)?.passiveTree?.unlockedNodeIds;
            string nodesText = NodesText(nodes);
            float nodesH = Mathf.Max(24f, Text.CalcHeight(nodesText, inRect.width - 24f));

            Rect body = new Rect(0f, 104f, inRect.width, inRect.height - 104f - 76f);
            Rect view = new Rect(0f, 0f, body.width - 18f, 420f + nodesH);
            Widgets.BeginScrollView(body, ref scroll, view);
            float y = 0f;

            // ── Isekai stats ───────────────────────────────────────────────────
            SectionLabel(view, ref y, "Isekai stats");
            float half = (view.width - 20f) / 2f;
            StatField(new Rect(0f, y, half, 24f), "STR", ref valStr, ref bufStr);
            StatField(new Rect(half + 20f, y, half, 24f), "INT", ref valInt, ref bufInt); y += 26f;
            StatField(new Rect(0f, y, half, 24f), "DEX", ref valDex, ref bufDex);
            StatField(new Rect(half + 20f, y, half, 24f), "WIS", ref valWis, ref bufWis); y += 26f;
            StatField(new Rect(0f, y, half, 24f), "VIT", ref valVit, ref bufVit);
            StatField(new Rect(half + 20f, y, half, 24f), "CHA", ref valCha, ref bufCha); y += 30f;

            // ── Level, and the two directions of derivation ────────────────────
            bool prevDerive = deriveLevel, prevFromLevel = statsFromLevel;
            Widgets.CheckboxLabeled(new Rect(0f, y, half + 10f, 24f), "Derive level from stats", ref deriveLevel);
            if (deriveLevel && !prevDerive) statsFromLevel = false;
            y += 26f;
            Widgets.CheckboxLabeled(new Rect(0f, y, half + 10f, 24f), "Apply stats from level", ref statsFromLevel);
            if (statsFromLevel && !prevFromLevel) deriveLevel = false;
            if (statsFromLevel && !prevFromLevel) RescaleStatsToLevel();
            y += 28f;

            if (deriveLevel)
            {
                int derived = DeriveLevelPreview();
                Widgets.Label(new Rect(0f, y, view.width, 24f), $"Level (derived): {derived}");
            }
            else
            {
                int before = valLevel;
                StatField(new Rect(0f, y, half, 24f), "Level", ref valLevel, ref bufLevel);
                if (statsFromLevel && valLevel != before) RescaleStatsToLevel();
            }
            y += 30f;

            string preview = PreviewTitle();
            Widgets.Label(new Rect(0f, y, view.width, 22f),
                $"Title preview: {(preview ?? "none — no stat clears the Beginner threshold")}");
            y += 30f;

            // ── Constellation ──────────────────────────────────────────────────
            SectionLabel(view, ref y, "Constellation");
            treeIndex = Cycler(view, ref y, "Tree", treeIndex, treeClasses.Count,
                treeClasses[treeIndex].Length == 0 ? "(none)" : treeClasses[treeIndex]);

            GUI.color = new Color(0.75f, 0.72f, 0.68f);
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(0f, y, view.width - 6f, nodesH), nodesText);
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
            y += nodesH + 8f;

            // ── Inventory ──────────────────────────────────────────────────────
            SectionLabel(view, ref y, "Inventory");
            StatField(new Rect(0f, y, half, 24f), "Set silver", ref valSilver, ref bufSilver);
            y += 30f;

            Widgets.EndScrollView();

            // ── Footer ─────────────────────────────────────────────────────────
            float fy = inRect.height - 70f;
            Widgets.CheckboxLabeled(new Rect(0f, fy, 220f, 24f), "Lock as authored", ref lockOnApply);

            float bw = (inRect.width - 10f) / 2f;
            if (Widgets.ButtonText(new Rect(0f, fy + 28f, bw, 34f), "Apply")) DoApply();
            if (Widgets.ButtonText(new Rect(bw + 10f, fy + 28f, bw, 34f), "Close")) Close();
        }

        // ── Derivations ─────────────────────────────────────────────────────────

        private int DeriveLevelPreview()
        {
            var stats = StagedStats();
            return PawnStatGenerator.CalculateLevelFromStats(stats);
        }

        /// <summary>
        /// Rescale the six stats to the typed level's point budget, keeping proportions.
        /// An even split only happens when the pawn has no allocation at all to preserve.
        /// Rounding drift lands on the largest stat so the total is exact.
        /// </summary>
        private void RescaleStatsToLevel()
        {
            int perLevel = IsekaiLevelingSettings.skillPointsPerLevel;
            int target = Mathf.Max(0, (valLevel - 1) * perLevel);
            int baseVal = IsekaiStatAllocation.BASE_STAT_VALUE;

            int[] alloc =
            {
                Mathf.Max(0, valStr - baseVal), Mathf.Max(0, valDex - baseVal),
                Mathf.Max(0, valVit - baseVal), Mathf.Max(0, valInt - baseVal),
                Mathf.Max(0, valWis - baseVal), Mathf.Max(0, valCha - baseVal),
            };
            int sum = alloc.Sum();

            int[] scaled = new int[6];
            if (sum <= 0)
            {
                for (int i = 0; i < 6; i++) scaled[i] = target / 6;
                scaled[0] += target - scaled.Sum();
            }
            else
            {
                for (int i = 0; i < 6; i++)
                    scaled[i] = Mathf.FloorToInt(alloc[i] * (float)target / sum);
                int biggest = 0;
                for (int i = 1; i < 6; i++) if (alloc[i] > alloc[biggest]) biggest = i;
                scaled[biggest] += target - scaled.Sum();
            }

            valStr = baseVal + scaled[0]; valDex = baseVal + scaled[1]; valVit = baseVal + scaled[2];
            valInt = baseVal + scaled[3]; valWis = baseVal + scaled[4]; valCha = baseVal + scaled[5];
            RefreshBuffers();
        }

        private IsekaiStatAllocation StagedStats() => new IsekaiStatAllocation
        {
            strength = valStr, dexterity = valDex, vitality = valVit,
            intelligence = valInt, wisdom = valWis, charisma = valCha
        };

        private string PreviewTitle() =>
            IsekaiBuildTitles.NameFor(IsekaiBuildTitles.Classify(StagedStats()));

        private string NodesText(List<string> nodes)
        {
            if (nodes == null || nodes.Count == 0)
                return "Nodes: none unlocked.";
            var labels = nodes.Select(id => NodeLabels.TryGetValue(id, out string l) ? l : id);
            return $"Nodes ({nodes.Count}): " + string.Join(", ", labels);
        }

        // ── Actions ─────────────────────────────────────────────────────────────

        private IsekaiCharacterSpec BuildStagedSpec()
        {
            if (statsFromLevel) RescaleStatsToLevel();

            var s = new IsekaiCharacterSpec
            {
                strength = valStr, dexterity = valDex, vitality = valVit,
                intelligence = valInt, wisdom = valWis, charisma = valCha,
                level = deriveLevel ? (int?)null : valLevel,
                constellation = treeClasses[treeIndex],
                inventorySilver = valSilver > 0 ? (int?)valSilver : null,
            };
            return s;
        }

        private void DoApply()
        {
            IsekaiCharacterForge.Apply(pawn, BuildStagedSpec(), thenLock: lockOnApply);
            if (!lockOnApply) IsekaiCharacterForge.SetLocked(pawn, false);
            Messages.Message($"Applied to {pawn.LabelShortCap}.", pawn, MessageTypeDefOf.TaskCompletion, historical: false);
        }

        // ── Small drawing helpers ───────────────────────────────────────────────

        private void SectionLabel(Rect view, ref float y, string label)
        {
            y += 6f;
            GUI.color = new Color(1f, 0.85f, 0.3f);
            Widgets.Label(new Rect(0f, y, view.width, 24f), label);
            GUI.color = Color.white;
            Widgets.DrawLineHorizontal(0f, y + 22f, view.width - 30f);
            y += 30f;
        }

        private static void StatField(Rect rect, string label, ref int value, ref string buffer)
        {
            Widgets.Label(new Rect(rect.x, rect.y, 60f, rect.height), label);
            Widgets.TextFieldNumeric(new Rect(rect.x + 62f, rect.y, rect.width - 62f, rect.height),
                ref value, ref buffer, 0f, 99999f);
        }

        private int Cycler(Rect view, ref float y, string label, int index, int count, string current)
        {
            Widgets.Label(new Rect(0f, y, 130f, 24f), label);
            if (count > 0)
            {
                if (Widgets.ButtonText(new Rect(135f, y, 28f, 24f), "<"))
                    index = (index - 1 + count) % count;
                Widgets.Label(new Rect(170f, y, view.width - 250f, 24f), current);
                if (Widgets.ButtonText(new Rect(view.width - 70f, y, 28f, 24f), ">"))
                    index = (index + 1) % count;
            }
            y += 28f;
            return index;
        }
    }
}
