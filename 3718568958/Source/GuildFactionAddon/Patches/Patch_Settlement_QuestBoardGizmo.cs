using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Adds a "View Quest Board" gizmo to the Guild Hall settlement on the world
    /// map. Postfix-extends Settlement.GetGizmos so we don't disturb the vanilla
    /// caravan / orbital trader gizmos.
    /// </summary>
    [HarmonyPatch(typeof(Settlement), nameof(Settlement.GetGizmos))]
    public static class Patch_Settlement_QuestBoardGizmo
    {
        private static bool _loggedOnce;

        [HarmonyPostfix]
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> values, Settlement __instance)
        {
            if (values != null)
            {
                foreach (var g in values) yield return g;
            }

            if (__instance == null) yield break;

            string facDefName = __instance.Faction?.def?.defName;
            if (!_loggedOnce)
            {
                _loggedOnce = true;
                Log.Message($"{GuildFactionMod.LogPrefix} Settlement.GetGizmos hit. Faction='{facDefName}' (target='{GuildRosterWorldComponent.GuildFactionDefName}')");
            }

            if (facDefName != GuildRosterWorldComponent.GuildFactionDefName) yield break;

            yield return new Command_Action
            {
                defaultLabel = "GuildFaction_QuestBoard_GizmoLabel".Translate(),
                defaultDesc = "GuildFaction_QuestBoard_GizmoDesc".Translate(),
                icon = GuildQuestBoardTextures.GizmoIcon ?? TexCommand.ForbidOff,
                action = () =>
                {
                    if (Find.WindowStack.IsOpen<Dialog_GuildQuestBoard>()) return;
                    Find.WindowStack.Add(new Dialog_GuildQuestBoard());
                }
            };
        }
    }
}

