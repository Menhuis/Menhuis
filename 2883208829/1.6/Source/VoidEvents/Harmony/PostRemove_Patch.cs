using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace VoidEvents
{
    /// <summary>When the last V.O.I.D. settlement falls, the planet killer is queued.</summary>
    [HarmonyPatch(typeof(Settlement), "PostRemove")]
    class PostRemove_Patch
    {
        public static void Prefix(Settlement __instance)
        {
            if (__instance.Faction?.def != VoidDefOf.RH_VOID)
            {
                return;
            }
            foreach (var settlement in Find.World.worldObjects.Settlements)
            {
                if (settlement != __instance && settlement.Faction?.def == VoidDefOf.RH_VOID)
                {
                    return;
                }
            }
            Map target = Find.AnyPlayerHomeMap;
            if (target == null)
            {
                return;
            }
            var parms = StorytellerUtility.DefaultParmsNow(VoidDefOf.Void_PlanetKiller.category, target);
            parms.faction = __instance.Faction;
            Find.Storyteller.incidentQueue.Add(VoidDefOf.Void_PlanetKiller, Find.TickManager.TicksGame + GenDate.TicksPerDay * 3, parms);
        }
    }
}
