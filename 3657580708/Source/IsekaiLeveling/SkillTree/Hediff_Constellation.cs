using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.SkillTree
{
    /// <summary>
    /// A constellation shown as a whole-body health condition, one per tree the pawn has
    /// entered, so the passive's CURRENT state is readable from the Health tab instead of
    /// only from the mod's own window.
    ///
    /// IT IS A READOUT AND NOTHING ELSE. Every bonus is already applied by
    /// PassiveTreeTracker; this hediff must never carry stage stat offsets or capMods or
    /// the tree would pay out twice. The def therefore has a single stage with no effects,
    /// and everything a player sees is generated here from the live tracker.
    ///
    /// Severity is the number of nodes taken in this tree. That is not cosmetic: vanilla's
    /// default ShouldRemove is `Severity &lt;= 0f`, so a freshly entered tree with only its
    /// start node still needs a positive value to survive the next health tick. Removal is
    /// driven by ConstellationHediffs.Sync instead, which is the only thing that knows the
    /// pawn has respecced.
    /// </summary>
    public class Hediff_Constellation : HediffWithComps
    {
        /// <summary>Which tree this represents. Scribed, since the def list is not ordered.</summary>
        public string treeClass;

        private PassiveTreeDef cachedTree;

        public PassiveTreeDef Tree
        {
            get
            {
                if (cachedTree != null && cachedTree.treeClass == treeClass) return cachedTree;
                if (string.IsNullOrEmpty(treeClass)) return null;

                List<PassiveTreeDef> all = DefDatabase<PassiveTreeDef>.AllDefsListForReading;
                for (int i = 0; i < all.Count; i++)
                    if (all[i].treeClass == treeClass) { cachedTree = all[i]; break; }
                return cachedTree;
            }
        }

        private IsekaiComponent Comp => pawn != null ? IsekaiComponent.GetCached(pawn) : null;

        /// <summary>
        /// The condition's name, and it is named per class rather than by a template:
        /// "knight's discipline", "ranger's instinct", "berserker's blood". A health tab
        /// lists states a body is in, so "Berserker constellation" read like a category
        /// heading sitting among real conditions.
        ///
        /// Kept in Keyed rather than on the tree def so both shipped languages can carry
        /// it. A tree with no key of its own falls back to the old template, so adding a
        /// thirteenth constellation cannot produce a blank label.
        /// </summary>
        public override string LabelBase
        {
            get
            {
                PassiveTreeDef t = Tree;
                if (t == null) return base.LabelBase;

                string key = "Isekai_Constellation_State_" + t.treeClass;
                return key.CanTranslate() ? key.Translate().ToString()
                                          : "Isekai_Constellation_Label".Translate(t.label).ToString();
            }
        }

        /// <summary>
        /// The bracketed half of the label, which is what the health list shows greyed after
        /// the name. The gimmick tier is the most useful thing to see at a glance; a tree
        /// whose gimmick is not unlocked yet shows its node count instead.
        /// </summary>
        public override string LabelInBrackets
        {
            get
            {
                PassiveTreeDef t = Tree;
                var comp = Comp;
                if (t == null || comp?.passiveTree == null) return base.LabelInBrackets;

                if (t.classGimmick != ClassGimmickType.None)
                {
                    int tier = comp.passiveTree.GetGimmickTierFor(t.classGimmick);
                    if (tier > 0) return "Isekai_Constellation_TierShort".Translate(tier);
                }
                return "Isekai_Constellation_NodesShort".Translate(
                    comp.passiveTree.UnlockedCountInTree(t));
            }
        }

        /// <summary>
        /// Suppresses vanilla's severity readout. Severity here is a node count used to keep
        /// the hediff alive, not a measure of how hurt anyone is, and printing it beside the
        /// label would read as a wound getting worse.
        /// </summary>
        public override string SeverityLabel => null;

        public override string Description
        {
            get
            {
                PassiveTreeDef t = Tree;
                return t != null && !string.IsNullOrEmpty(t.treeDescription)
                    ? t.treeDescription
                    : base.Description;
            }
        }

        /// <summary>The live block: nodes taken, gimmick tier, and what it is paying right now.</summary>
        public override string TipStringExtra
        {
            get
            {
                PassiveTreeDef t = Tree;
                var comp = Comp;
                if (t == null || comp == null) return base.TipStringExtra;
                return ConstellationReadout.DescribeTree(pawn, comp, t);
            }
        }

        /// <summary>
        /// Never self-removes. The tracker owns whether the pawn still has this tree, and
        /// Sync is what takes the hediff away on a respec or a declass.
        /// </summary>
        public override bool ShouldRemove => false;

        public override bool Visible => true;

        /// <summary>
        /// One row per class, so a second class must not be folded into the first. The
        /// game merges any two hediffs of one def on one part (Hediff.TryMergeWith), and
        /// every constellation shares a def and the whole body: a multiclassed pawn's
        /// second row was swallowed as it was added, and the Health tab listed only the
        /// first class's passive (Sync then tried again every rare tick).
        /// </summary>
        public override bool TryMergeWith(Hediff other)
        {
            return other is Hediff_Constellation c && c.treeClass == treeClass && base.TryMergeWith(other);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref treeClass, "treeClass");
        }
    }

    /// <summary>
    /// Keeps the whole-body constellation hediffs matching the trees the pawn has actually
    /// entered. Called from IsekaiComponent's rare tick, which covers every route a tree can
    /// be gained or lost by: unlocking a node, a respec orb, a full respec, dev tools, and
    /// the NPC reconcile pass.
    /// </summary>
    public static class ConstellationHediffs
    {
        private static HediffDef defCached;
        private static bool defLookedUp;

        private static HediffDef Def
        {
            get
            {
                if (!defLookedUp)
                {
                    defLookedUp = true;
                    defCached = DefDatabase<HediffDef>.GetNamedSilentFail("Isekai_Constellation");
                }
                return defCached;
            }
        }

        public static void Sync(Pawn pawn, IsekaiComponent comp)
        {
            if (pawn?.health?.hediffSet == null || comp?.passiveTree == null) return;
            HediffDef def = Def;
            if (def == null) return;

            // The common case, by a wide margin: a pawn with no constellation at all.
            // GetEnteredTrees walks all twelve trees and every node in them, so short of
            // an early-out this rare tick would pay ~670 set probes per pawn to learn
            // nothing. One int compare covers every untouched colonist and NPC. Pawns who
            // HAD a tree and lost all of it (a full respec, ReconcileToLevel, ResetToFresh)
            // land here too, and their rows come off.
            if (comp.passiveTree.UnlockedCount == 0)
            {
                for (int i = pawn.health.hediffSet.hediffs.Count - 1; i >= 0; i--)
                    if (pawn.health.hediffSet.hediffs[i] is Hediff_Constellation stale)
                        pawn.health.RemoveHediff(stale);
                return;
            }

            // What the pawn should have.
            List<PassiveTreeDef> entered = comp.passiveTree.GetEnteredTrees();

            // What the pawn does have. Collected first rather than removed inside the walk,
            // because RemoveHediff mutates the very list hediffSet.hediffs enumerates.
            List<Hediff_Constellation> present = null;
            List<Hediff> all = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < all.Count; i++)
                if (all[i] is Hediff_Constellation h)
                    (present ?? (present = new List<Hediff_Constellation>())).Add(h);

            // Drop the ones that no longer apply, and refresh the severity of the keepers so
            // the count stays honest as nodes are spent.
            if (present != null)
            {
                for (int i = present.Count - 1; i >= 0; i--)
                {
                    Hediff_Constellation h = present[i];
                    PassiveTreeDef tree = h.Tree;
                    bool stillEntered = tree != null && entered != null && entered.Contains(tree);
                    if (!stillEntered)
                    {
                        pawn.health.RemoveHediff(h);
                        present.RemoveAt(i);
                        continue;
                    }
                    float nodes = comp.passiveTree.UnlockedCountInTree(tree);
                    if (!Mathf.Approximately(h.Severity, nodes)) h.Severity = Mathf.Max(0.01f, nodes);
                }
            }

            if (entered == null) return;

            // Add the ones that are missing.
            for (int i = 0; i < entered.Count; i++)
            {
                PassiveTreeDef tree = entered[i];
                if (tree == null) continue;

                bool have = false;
                if (present != null)
                    for (int j = 0; j < present.Count; j++)
                        if (present[j].treeClass == tree.treeClass) { have = true; break; }
                if (have) continue;

                var hediff = (Hediff_Constellation)HediffMaker.MakeHediff(def, pawn);
                hediff.treeClass = tree.treeClass;
                hediff.Severity = Mathf.Max(0.01f, comp.passiveTree.UnlockedCountInTree(tree));
                pawn.health.AddHediff(hediff);          // no body part: whole body
            }
        }
    }
}
