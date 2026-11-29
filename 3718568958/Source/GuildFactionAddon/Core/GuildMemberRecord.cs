using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Persistent record of one Guild member. Stored in GuildRosterWorldComponent.
    /// The Pawn reference is resolved via Scribe_References against WorldPawns.
    /// </summary>
    public class GuildMemberRecord : IExposable
    {
        public Pawn pawn;
        public GuildRank rank;
        public bool isLeo;
        public bool isGuildMaster;
        public bool isAlive = true;

        // Index into GuildIdentities.All — drives canonical name/gender/hair.
        // Defaults to -1 for legacy saves; resolved by rank-order on PostLoadInit.
        public int slotIndex = -1;

        // Fallback identity info kept around even if the Pawn ref becomes null
        // (e.g. cleared after a very long time in WorldPawns).
        public string savedName;
        public int savedThingId = -1;

        // Which revision of the canonical stat-bias profile this member has had
        // applied. Compared against GuildRosterGenerator.CurrentBiasVersion:
        // when the stored value is lower, the bias (and Arthur's fixed level)
        // is re-applied once, then the version is stamped. Bumping the constant
        // re-runs the migration on existing saves without touching anything
        // else. Legacy saves scribe 0 and therefore migrate on next load.
        public int statsBiasVersion;

        // Which revision of the persona skill profile this member has had
        // applied, compared against GuildRosterGenerator.CurrentSkillProfileVersion.
        // Legacy saves scribe 0 and therefore get profiled on next load.
        public int skillProfileVersion;

        public GuildMemberRecord() { }

        public GuildMemberRecord(Pawn pawn, GuildRank rank, bool isLeo, bool isGuildMaster, int slotIndex = -1)
        {
            this.pawn = pawn;
            this.rank = rank;
            this.isLeo = isLeo;
            this.isGuildMaster = isGuildMaster;
            this.isAlive = pawn != null && !pawn.Dead;
            this.savedName = pawn?.Name?.ToStringFull ?? "Unknown";
            this.savedThingId = pawn?.thingIDNumber ?? -1;
            this.slotIndex = slotIndex;
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref rank, "rank", GuildRank.E);
            Scribe_Values.Look(ref isLeo, "isLeo", false);
            Scribe_Values.Look(ref isGuildMaster, "isGuildMaster", false);
            Scribe_Values.Look(ref isAlive, "isAlive", true);
            Scribe_Values.Look(ref slotIndex, "slotIndex", -1);
            Scribe_Values.Look(ref savedName, "savedName", "Unknown");
            Scribe_Values.Look(ref savedThingId, "savedThingId", -1);
            Scribe_Values.Look(ref statsBiasVersion, "statsBiasVersion", 0);
            Scribe_Values.Look(ref skillProfileVersion, "skillProfileVersion", 0);

            // Refresh alive flag on load if the Pawn is actually dead.
            if (Scribe.mode == LoadSaveMode.PostLoadInit && pawn != null && pawn.Dead)
            {
                isAlive = false;
            }
        }
    }
}
