using System;
using System.Linq;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Fires the addon's quest-offer incidents directly.
    ///
    /// WHY THIS EXISTS: our quest incidents use category GiveQuest with
    /// targetTags Map_PlayerHome. No vanilla storyteller comp draws that
    /// combination from a random pool — every vanilla GiveQuest incident that
    /// targets Map_PlayerHome (GiveQuest_Beggars, GiveQuest_ReliquaryPilgrims,
    /// GiveQuest_MechanoidSignal, ...) is named explicitly inside a
    /// StorytellerComp entry in Storytellers.xml. The only comp that selects
    /// GiveQuest *by category* is StorytellerCompProperties_RandomEpicQuest,
    /// which works off World-targeted quest scripts.
    ///
    /// Net effect: the storyteller can never pick these incidents on its own,
    /// so the addon schedules them itself from its GameComponents.
    /// </summary>
    public static class GuildIncidentScheduler
    {
        /// <summary>
        /// Attempt to run an incident on a player home map. Honours the
        /// incident's own CanFireNow gating (goodwill thresholds, earliestDay,
        /// roster availability) rather than forcing it, so a scheduled attempt
        /// that fails its preconditions simply reports false and can be retried
        /// later. Returns true only when the incident actually executed.
        /// </summary>
        public static bool TryFire(string incidentDefName)
        {
            var def = DefDatabase<IncidentDef>.GetNamedSilentFail(incidentDefName);
            if (def == null) return false;

            Map map = Find.Maps?.FirstOrDefault(m =>
                m != null && m.IsPlayerHome && m.mapPawns?.FreeColonistsSpawnedCount > 0);
            if (map == null) return false;

            try
            {
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(def.category, map);
                if (!def.Worker.CanFireNow(parms)) return false;
                return def.Worker.TryExecute(parms);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Scheduled incident '{incidentDefName}' failed: {ex.Message}");
                return false;
            }
        }

        /// <summary>Guild faction lookup, or null if it isn't in this world.</summary>
        public static Faction GetGuild()
        {
            return Find.FactionManager?.AllFactionsListForReading
                ?.FirstOrDefault(f => f?.def?.defName == GuildRosterWorldComponent.GuildFactionDefName);
        }
    }
}
