using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection;
using Verse.AI;

namespace AutoCastSpecialistCommands
{
    [HarmonyPatch]
    public static class Patch_JobDriver_StudyInteract_MakeNewToils
    {
        public static bool Prepare()
        {
            bool jobDriverExists = AccessTools.TypeByName("RimWorld.JobDriver_StudyInteract") != null;
            return jobDriverExists;
        }

        public static MethodInfo TargetMethod()
        {
            return AccessTools.Method(AccessTools.TypeByName("RimWorld.JobDriver_StudyInteract"), "MakeNewToils");
        }

        public static void Postfix(JobDriver_StudyInteract __instance, ref IEnumerable<Toil> __result)
        {
            if (AutoCastDefs.VoidCommandDef == null)
                return;

            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.VoidCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastVoidCommand);

            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.MajordomoWorkCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastMajordomoWorkCommand);
        }
    }
}