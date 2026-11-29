using LudeonTK;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Debug actions accessible via the in-game debug menu (Dev Mode → Debug Actions).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class GuildDebugActions
    {
        [DebugAction("Guild Faction", "Force Recruitment Quest Roll",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void ForceRecruitmentQuestRoll()
        {
            Map map = Find.CurrentMap;
            if (map == null)
            {
                Messages.Message("[GuildFaction] No current map.", MessageTypeDefOf.RejectInput);
                return;
            }

            var incidentDef = DefDatabase<IncidentDef>.GetNamedSilentFail("GuildFaction_RecruitmentDuel");
            if (incidentDef == null)
            {
                Messages.Message("[GuildFaction] IncidentDef 'GuildFaction_RecruitmentDuel' not found.",
                    MessageTypeDefOf.RejectInput);
                return;
            }

            var parms = StorytellerUtility.DefaultParmsNow(incidentDef.category, map);
            parms.forced = true;

            bool success = incidentDef.Worker.TryExecute(parms);
            if (!success)
            {
                Messages.Message(
                    "[GuildFaction] Recruitment quest generation failed — check log. " +
                    "(Need goodwill ≥ 25, at least one Isekai-leveled colonist, and Guild non-hostile.)",
                    MessageTypeDefOf.RejectInput);
            }
        }

        [DebugAction("Guild Faction", "Force First Recruitment (ignore goodwill)",
            actionType = DebugActionType.Action,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void ForceFirstRecruitment()
        {
            var gc = GuildDuelGameComponent.Get();
            if (gc == null)
            {
                Messages.Message("[GuildFaction] GuildDuelGameComponent not found.",
                    MessageTypeDefOf.RejectInput);
                return;
            }

            // Reset the one-shot flag so TryFireFirstRecruitment can run.
            gc.ResetFirstRecruitmentFlag();

            Map map = Find.CurrentMap;
            if (map == null)
            {
                Messages.Message("[GuildFaction] No current map.", MessageTypeDefOf.RejectInput);
                return;
            }

            var incidentDef = DefDatabase<IncidentDef>.GetNamedSilentFail("GuildFaction_RecruitmentDuel");
            if (incidentDef == null)
            {
                Messages.Message("[GuildFaction] IncidentDef not found.", MessageTypeDefOf.RejectInput);
                return;
            }

            var parms = StorytellerUtility.DefaultParmsNow(incidentDef.category, map);
            parms.forced = true;

            bool success = incidentDef.Worker.TryExecute(parms);
            if (success)
            {
                gc.MarkFirstRecruitmentTriggered();
                Messages.Message("[GuildFaction] First recruitment quest fired.",
                    MessageTypeDefOf.PositiveEvent);
            }
            else
            {
                Messages.Message(
                    "[GuildFaction] Quest generation failed — need at least one Isekai-leveled colonist.",
                    MessageTypeDefOf.RejectInput);
            }
        }
    }
}
