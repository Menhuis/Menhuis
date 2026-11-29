using System.Collections.Generic;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Tracks pawns whose Isekai rank must stay fixed even though they aren't
    /// part of the 40-member Guild roster — currently the recruitment-duel
    /// challenger.
    ///
    /// WHY THIS EXISTS: IsekaiLeveling's RaidRankPatches postfixes
    /// LordMaker.MakeNewLord and runs RaidRankSystem.ProcessRaidPawns over the
    /// group. That re-rolls each pawn's rank relative to the colony's strongest
    /// member, regenerates their stats, rewrites currentLevel, and finally calls
    /// UpdateRankTraitFromStats. Because the duel spawns its challenger into a
    /// hostile faction under LordJob_AssaultColony, the duelist was being
    /// re-ranked immediately after we set them up — so a quest advertising an
    /// A-rank challenger could spawn any rank at all.
    ///
    /// Pinning the pawn here lets PawnStatGenerator_AssignRankTrait_Guard undo
    /// that overwrite, the same way it already protects roster members.
    /// </summary>
    public class GuildPinnedRankRegistry : GameComponent
    {
        private Dictionary<int, string> pinned = new Dictionary<int, string>();
        private List<int> _scribeKeys;
        private List<string> _scribeVals;

        public GuildPinnedRankRegistry(Game game) { }

        public static GuildPinnedRankRegistry Get()
        {
            return Current.Game?.GetComponent<GuildPinnedRankRegistry>();
        }

        public void Pin(Pawn pawn, string rankSuffix)
        {
            if (pawn == null || string.IsNullOrEmpty(rankSuffix)) return;
            pinned[pawn.thingIDNumber] = rankSuffix;
        }

        public void Unpin(Pawn pawn)
        {
            if (pawn == null) return;
            pinned.Remove(pawn.thingIDNumber);
        }

        /// <summary>Pinned rank suffix for this pawn, or null if unpinned.</summary>
        public string GetPinnedRank(Pawn pawn)
        {
            if (pawn == null) return null;
            return pinned.TryGetValue(pawn.thingIDNumber, out var suffix) ? suffix : null;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(
                ref pinned, "pinned",
                LookMode.Value, LookMode.Value,
                ref _scribeKeys, ref _scribeVals);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && pinned == null)
                pinned = new Dictionary<int, string>();
        }
    }
}
