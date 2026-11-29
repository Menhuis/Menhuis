using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ScenarioAdditions
{
	[StaticConstructorOnStartup]
	internal static class HarmonyInit
	{
		static HarmonyInit()
		{
			new Harmony("CP.ScenarioAdditions").PatchAll();
		}
	}

	/// <summary>Adds the scenario's "call for reinforcements" buttons next to a drafted colonist's gizmos.</summary>
	[HarmonyPatch(typeof(Pawn_DraftController), "GetGizmos")]
	public static class Pawn_DraftController_GetGizmos_Patch
	{
		// Pass-through postfix: the original gizmos are streamed out once and ours are appended, instead of
		// enumerating the original iterator twice (Any() followed by ToList()) every frame.
		public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn_DraftController __instance)
		{
			bool any = false;
			foreach (Gizmo gizmo in __result)
			{
				any = true;
				yield return gizmo;
			}
			if (!any || !__instance.Drafted || Find.CurrentMap == null || Find.World?.renderer == null
				|| Find.World.renderer.wantedMode == WorldRenderMode.Planet)
			{
				yield break;
			}
			foreach (ScenPart scenPart in Find.Scenario.AllParts)
			{
				if (scenPart is ScenPart_CallForReinforcements part && part.factionRequirement != null)
				{
					yield return MakeGizmo(part);
				}
			}
		}

		private static Gizmo MakeGizmo(ScenPart_CallForReinforcements part)
		{
			var factionToCall = Find.FactionManager.FirstFactionOfDef(part.factionRequirement.faction);
			return new Command_Action
			{
				defaultLabel = part.gizmoLabel,
				defaultDesc = part.gizmoDesc,
				icon = ContentFinder<Texture2D>.Get(part.gizmoIconTexPath),
				Disabled = !CanCall(part, factionToCall),
				action = delegate
				{
					IncidentParms incidentParms = new IncidentParms();
					incidentParms.target = Find.CurrentMap;
					incidentParms.faction = factionToCall;
					incidentParms.raidArrivalModeForQuickMilitaryAid = true;
					incidentParms.points = DiplomacyTuning.RequestedMilitaryAidPointsRange.RandomInRange;
					factionToCall.lastMilitaryAidRequestTick = Find.TickManager.TicksGame;
					IncidentDefOf.RaidFriendly.Worker.TryExecute(incidentParms);
				}
			};
		}

		private static bool CanCall(ScenPart_CallForReinforcements scenPart, Faction factionToCall)
		{
			if (factionToCall == null)
			{
				return false;
			}
			if (scenPart.cooldownTicks != -1 && Find.TickManager.TicksGame < factionToCall.lastMilitaryAidRequestTick + scenPart.cooldownTicks)
			{
				return false;
			}
			if (scenPart.factionRequirement != null && factionToCall.GoodwillWith(Faction.OfPlayer) < scenPart.factionRequirement.goodwill)
			{
				return false;
			}
			return true;
		}
	}
}
