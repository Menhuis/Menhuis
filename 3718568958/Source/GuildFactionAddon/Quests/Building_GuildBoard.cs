using System.Collections.Generic;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Buildable wooden notice board (unlocked by Complex Furniture). Its
    /// gizmo opens the same Dialog_GuildQuestBoard the Guild Hall settlement
    /// offers on the world map, so the player can take contracts from home.
    ///
    /// Guards: friendly message if the Guild faction doesn't exist in this
    /// world (mid-save install where the prompt was declined) or is hostile
    /// (quests suspended, mirrors the hunt-quest block).
    /// </summary>
    public class Building_GuildBoard : Building
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos()) yield return g;

            if (Faction != Faction.OfPlayer) yield break;

            yield return new Command_Action
            {
                defaultLabel = "GuildFaction_QuestBoard_GizmoLabel".Translate(),
                defaultDesc = "GuildFaction_QuestBoard_GizmoDesc".Translate(),
                icon = GuildQuestBoardTextures.GizmoIcon ?? TexCommand.ForbidOff,
                action = OpenBoard
            };
        }

        private static void OpenBoard()
        {
            var guild = Find.FactionManager?.FirstFactionOfDef(
                DefDatabase<FactionDef>.GetNamedSilentFail(
                    GuildRosterWorldComponent.GuildFactionDefName));

            if (guild == null)
            {
                Messages.Message("GuildFaction_Board_NoGuild".Translate(),
                    MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            if (guild.HostileTo(Faction.OfPlayer))
            {
                Messages.Message("GuildFaction_Board_GuildHostile".Translate(),
                    MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            if (Find.WindowStack.IsOpen<Dialog_GuildQuestBoard>()) return;
            Find.WindowStack.Add(new Dialog_GuildQuestBoard());
        }
    }
}
