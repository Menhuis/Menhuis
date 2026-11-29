using System.Collections.Generic;
using RimWorld;
using Verse;
using IsekaiLeveling.MobRanking;

namespace IsekaiLeveling
{
    /// <summary>
    /// Social (opinion) thoughts between Isekai pawns: awe of the far stronger, contempt from the
    /// powerful toward the far weaker, kinship between pawns of the same constellation, and
    /// friction between opposed constellations.
    /// </summary>
    public class ThoughtWorker_IsekaiRankSocial : ThoughtWorker
    {
        private const int AWE_GAP = 3;        // tiers above me before I'm in awe
        private const int CONTEMPT_GAP = 3;   // tiers below me before I look down on them

        /// <summary>Constellation pairs that fundamentally disagree. Order-insensitive.</summary>
        private static readonly HashSet<string> RivalPairs = new HashSet<string>
        {
            "Paladin|Berserker",
            "Berserker|Sage",
            "Leader|Survivor",
        };

        private static bool AreRivals(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == b) return false;
            // Normalise ordering so one entry covers both directions.
            string key = string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
            return RivalPairs.Contains(key);
        }

        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (p == null || other == null || p == other) return ThoughtState.Inactive;
            if (!IsekaiLevelingSettings.enableIsekaiMoodThoughts) return ThoughtState.Inactive;
            if (!p.RaceProps.Humanlike || !other.RaceProps.Humanlike) return ThoughtState.Inactive;
            if (!RelationsUtility.PawnsKnowEachOther(p, other)) return ThoughtState.Inactive;

            var mine = IsekaiComponent.GetCached(p);
            var theirs = IsekaiComponent.GetCached(other);
            if (mine == null || theirs == null) return ThoughtState.Inactive;

            switch (def.defName)
            {
                case "Isekai_AweOfPower":
                {
                    int gap = (int)theirs.GetRank() - (int)mine.GetRank();
                    return gap >= AWE_GAP ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
                }

                case "Isekai_ContemptForWeak":
                {
                    // Only the genuinely powerful sneer, and only at the far weaker.
                    if (mine.GetRank() < MobRankTier.A) return ThoughtState.Inactive;
                    int gap = (int)mine.GetRank() - (int)theirs.GetRank();
                    return gap >= CONTEMPT_GAP ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
                }

                case "Isekai_KindredConstellation":
                {
                    string a = mine.passiveTree?.assignedTree;
                    string b = theirs.passiveTree?.assignedTree;
                    if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return ThoughtState.Inactive;
                    return a == b ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
                }

                case "Isekai_RivalConstellation":
                {
                    string a = mine.passiveTree?.assignedTree;
                    string b = theirs.passiveTree?.assignedTree;
                    return AreRivals(a, b) ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
                }
            }
            return ThoughtState.Inactive;
        }
    }
}
