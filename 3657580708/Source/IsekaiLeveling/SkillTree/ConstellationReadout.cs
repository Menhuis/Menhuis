using System.Collections.Generic;
using System.Text;
using Verse;

namespace IsekaiLeveling.SkillTree
{
    /// <summary>
    /// The single place that turns a class gimmick's LIVE state into words.
    ///
    /// This used to live inside ITab_IsekaiStats.DrawVanillaGimmick as a switch mixed in
    /// with GUI calls, which meant a second surface wanting the same sentence had to copy
    /// thirteen cases and then drift out of step with them. Both the stats tab and the
    /// health-tab hediff now read from here, so a gimmick retune is written once.
    ///
    /// Nothing in this file touches UnityEngine or Widgets on purpose: a hediff's tooltip
    /// is built outside OnGUI, and pulling GUI types into that path is how a readout ends
    /// up throwing on a background thread.
    /// </summary>
    public static class ConstellationReadout
    {
        /// <summary>
        /// The live line for one gimmick: "+12% melee damage", "3 stacks", "inactive".
        /// <paramref name="active"/> is true when the gimmick is currently paying out, which
        /// is what callers colour on.
        /// </summary>
        public static string GimmickStatus(Pawn pawn, IsekaiComponent comp,
                                           ClassGimmickType gimmick, int tier, out bool active)
        {
            active = false;
            if (pawn == null || comp?.passiveTree == null || gimmick == ClassGimmickType.None || tier <= 0)
                return "Isekai_Constellation_Inactive".Translate();

            var t = comp.passiveTree;
            float bonus = 0f;
            string paying = null, idle = null;

            switch (gimmick)
            {
                case ClassGimmickType.WrathOfTheFallen:
                    bonus = PassiveTreeTracker.CalcWrathOfTheFallen(pawn, tier);
                    paying = "Isekai_Constellation_MeleeDamage"; break;
                case ClassGimmickType.ArcaneOverflow:
                    bonus = PassiveTreeTracker.CalcArcaneOverflow(pawn, tier);
                    paying = "Isekai_Constellation_PsychicSensitivity"; break;
                case ClassGimmickType.DivineRetribution:
                    bonus = t.CalcDivineRetribution();
                    paying = "Isekai_Constellation_NextStrike";
                    idle = "Isekai_Constellation_DamageStored".Translate(t.retributionStoredDamage); break;
                case ClassGimmickType.InnerCalm:
                    bonus = t.CalcInnerCalm();
                    paying = "Isekai_Constellation_TendSurgery";
                    idle = "Isekai_Constellation_BuildingCalm".Translate(); break;
                case ClassGimmickType.PredatorFocus:
                    bonus = t.CalcPredatorFocus();
                    paying = "Isekai_Constellation_ShootingAccuracy";
                    idle = "Isekai_Constellation_Stacks".Translate(t.huntMarkStacks); break;
                case ClassGimmickType.CounterStrike:
                    bonus = t.CalcCounterStrike();
                    paying = "Isekai_Constellation_MeleeDamage";
                    idle = "Isekai_Constellation_Charges".Translate(t.counterStrikeCharges); break;
                case ClassGimmickType.MasterworkInsight:
                    bonus = PassiveTreeTracker.CalcMasterworkInsight(pawn, tier);
                    paying = "Isekai_Constellation_WorkSpeed"; break;
                case ClassGimmickType.RallyingPresence:
                    bonus = PassiveTreeTracker.CalcRallyingPresence(pawn, tier);
                    paying = "Isekai_Constellation_SocialImpact";
                    idle = "Isekai_Constellation_NoColonists".Translate(); break;
                case ClassGimmickType.UnyieldingSpirit:
                    bonus = PassiveTreeTracker.CalcUnyieldingSpirit(pawn, tier);
                    paying = "Isekai_Constellation_ImmunityRest";
                    idle = "Isekai_Constellation_MoodTooHigh".Translate(); break;
                case ClassGimmickType.BloodFrenzy:
                    bonus = t.CalcBloodFrenzy();
                    paying = "Isekai_Constellation_MeleeAndSpeed";
                    idle = "Isekai_Constellation_Stacks".Translate(t.frenzyStacks); break;
                case ClassGimmickType.EurekaSynthesis:
                    bonus = t.CalcEurekaSynthesis();
                    paying = "Isekai_Constellation_TendQuality";
                    idle = "Isekai_Constellation_Stacks".Translate(t.eurekaInsightStacks); break;
                case ClassGimmickType.PackAlpha:
                    bonus = PassiveTreeTracker.CalcPackAlpha(pawn, tier);
                    paying = "Isekai_Constellation_TamingTraining";
                    idle = "Isekai_Constellation_NoBondedAnimals".Translate(); break;
            }

            if (bonus > 0f && paying != null)
            {
                active = true;
                return "Isekai_Constellation_BonusLine".Translate(
                    bonus.ToStringPercent("F0"), paying.Translate());
            }
            return idle ?? "Isekai_Constellation_Inactive".Translate();
        }

        /// <summary>
        /// The gimmick's authored display name, taken from whichever tree declares it, so a
        /// rename in the def does not need a matching edit here. Falls back to the enum name.
        /// </summary>
        public static string GimmickName(ClassGimmickType gimmick)
        {
            if (gimmick == ClassGimmickType.None) return null;
            List<PassiveTreeDef> all = DefDatabase<PassiveTreeDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
                if (all[i].classGimmick == gimmick && !string.IsNullOrEmpty(all[i].classGimmickName))
                    return all[i].classGimmickName;
            return gimmick.ToString();
        }

        /// <summary>
        /// The full readout for ONE constellation: how far into it the pawn is, and what its
        /// gimmick is doing right now. Used as the hediff tooltip body.
        /// </summary>
        public static string DescribeTree(Pawn pawn, IsekaiComponent comp, PassiveTreeDef tree)
        {
            if (tree == null || comp?.passiveTree == null) return string.Empty;

            var t = comp.passiveTree;
            var sb = new StringBuilder();

            int taken = t.UnlockedCountInTree(tree);
            int total = tree.nodes?.Count ?? 0;
            sb.AppendLine("Isekai_Constellation_NodesLine".Translate(taken, total));

            if (tree.classGimmick != ClassGimmickType.None)
            {
                int tier = t.GetGimmickTierFor(tree.classGimmick);
                string name = GimmickName(tree.classGimmick);
                if (tier > 0)
                {
                    string status = GimmickStatus(pawn, comp, tree.classGimmick, tier, out _);
                    sb.AppendLine();
                    sb.AppendLine("Isekai_Constellation_GimmickLine".Translate(name, tier, status));
                }
                else
                {
                    sb.AppendLine();
                    sb.AppendLine("Isekai_Constellation_GimmickLocked".Translate(name));
                }
                if (!string.IsNullOrEmpty(tree.classGimmickDescription))
                {
                    sb.AppendLine();
                    sb.AppendLine(tree.classGimmickDescription);
                }
            }

            return sb.ToString().TrimEndNewlines();
        }
    }
}
