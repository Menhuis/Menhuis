using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VoidEvents
{
    /// <summary>Factions can carry an <see cref="Extension"/> that forces how their raids arrive and which events fire with them.</summary>
    [HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "TryExecuteWorker", new Type[] { typeof(IncidentParms) })]
    public static class IncidentWorker_RaidEnemy_TryExecuteWorker
    {
        [HarmonyPrefix]
        public static bool TryExecuteWorkerPrefix(ref IncidentParms parms)
        {
            Extension ext = parms.faction?.def.GetModExtension<Extension>();
            if (ext == null)
            {
                return true;
            }
            if (ext.arrivalMode != null)
            {
                parms.raidArrivalMode = ext.arrivalMode;
            }
            if (ext.strategy != null)
            {
                parms.raidStrategy = ext.strategy;
            }
            // The events that accompany the raid only make sense for a raid on a map that is not V.O.I.D.'s own.
            if (ext.incidentsOnArrival != null && parms.target is Map map && map.ParentFaction?.def != VoidDefOf.RH_VOID)
            {
                foreach (var incident in ext.incidentsOnArrival)
                {
                    incident.Worker.TryExecute(StorytellerUtility.DefaultParmsNow(incident.category, parms.target));
                }
            }
            return true;
        }
    }

    public class Extension : DefModExtension
    {
#pragma warning disable CS0649
        public PawnsArrivalModeDef arrivalMode;
        public List<IncidentDef> incidentsOnArrival;
        public RaidStrategyDef strategy;
#pragma warning restore CS0649
    }
}
