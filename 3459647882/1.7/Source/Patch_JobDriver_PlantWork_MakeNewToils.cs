using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using Verse.AI;
using Verse;

namespace AutoCastSpecialistCommands
{
    [HarmonyPatch(typeof(JobDriver_PlantWork), "MakeNewToils")]
    public static class Patch_JobDriver_PlantWork_MakeNewToils
    {
        public static void Postfix(JobDriver_PlantWork __instance, ref IEnumerable<Toil> __result)
        {
            JobDef jobDef = __instance?.job?.def;
            if (jobDef == null)
                return;

            if (jobDef != JobDefOf.PlantSeed &&
                jobDef != JobDefOf.Harvest &&
                jobDef != JobDefOf.HarvestDesignated &&
                jobDef != JobDefOf.CutPlant &&
                jobDef != JobDefOf.CutPlantDesignated)
                return;

            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.FarmingCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastFarmingCommand);

            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.MajordomoWorkCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastMajordomoWorkCommand);
        }
    }
}