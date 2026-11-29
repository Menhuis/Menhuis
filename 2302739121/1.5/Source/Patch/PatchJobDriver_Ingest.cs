using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse.AI;

namespace GrazeUp.Patch
{
    [HarmonyPatch(typeof(JobDriver_Ingest))]
    [HarmonyPatch("PrepareToIngestToils_ToolUser")]
    class PatchJobDriver_Ingest_PrepareToIngestToils_ToolUser
    {
        static MethodInfo prepareToIngestPlant = AccessTools.Method(typeof(JobDriver_Ingest), "PrepareToIngestToils_NonToolUser");

        static bool Prefix(
            JobDriver_Ingest __instance,
            ref IEnumerable<Toil> __result
        ) {
            if (__instance.job.GetTarget(TargetIndex.A).Thing is Plant) {
                object[] arguments = { };
                __result = (IEnumerable<Toil>) prepareToIngestPlant.Invoke(__instance, arguments);
                return false;
            }

            return true;
        }
    }

}
