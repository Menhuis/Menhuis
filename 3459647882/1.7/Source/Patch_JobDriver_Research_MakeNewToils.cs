using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using Verse.AI;

namespace AutoCastSpecialistCommands
{
    [HarmonyPatch(typeof(JobDriver_Research), "MakeNewToils")]
    public static class Patch_JobDriver_Research_MakeNewToils
    {
        public static void Postfix(JobDriver __instance, ref IEnumerable<Toil> __result)
        {
            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.ResearchCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastResearchCommand);

            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.MajordomoWorkCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastMajordomoWorkCommand);
        }
    }
}