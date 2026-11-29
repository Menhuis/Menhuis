using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace AutoCastSpecialistCommands
{
    [HarmonyPatch(typeof(JobDriver_DoBill), "MakeNewToils")]
    public static class Patch_JobDriver_DoBill_MakeNewToils
    {
        public static void Postfix(JobDriver_DoBill __instance, ref IEnumerable<Toil> __result)
        {
            RecipeDef recipe = __instance.job?.bill?.recipe;
            if (recipe == null)
                return;

            if (recipe.workSkill == SkillDefOf.Crafting)
            {
                AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.ProductionCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastProductionCommand);
            }

            if (recipe.workSkill == SkillDefOf.Cooking)
            {
                AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.CookingCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastCookingCommand);
            }

            AutoCastToilInjector.Inject(__instance, ref __result, AutoCastDefs.MajordomoWorkCommandDef, AutoCastSpecialistCommands.settings.enableAutoCastMajordomoWorkCommand);
        }
    }
}