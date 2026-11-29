using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using Verse.AI;

namespace AutoCastSpecialistCommands
{
    [HarmonyPatch(typeof(JobDriver_Mine), "MakeNewToils")]
    public static class Patch_JobDriver_Mine_MakeNewToils
    {
        public static void Postfix(JobDriver_Mine __instance, ref IEnumerable<Toil> __result)
        {
            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.MiningCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastMiningCommand);

            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.MajordomoWorkCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastMajordomoWorkCommand);
        }
    }
}