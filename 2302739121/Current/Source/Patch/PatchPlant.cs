using HarmonyLib;
using RimWorld;
using Verse;

namespace GrazeUp.Patch
{
    [HarmonyPatch(typeof(Plant))]
    [HarmonyPatch("IngestedCalculateAmounts")]
    class PatchPlant_IngestedCalculateAmounts
    {
        static bool Prefix(
            Plant __instance,
            Pawn ingester,
            float nutritionWanted,
            out int numTaken,
            out float nutritionIngested
        ) {
            numTaken = 0;

            float baseNutrition = __instance.GetStatValue(StatDefOf.Nutrition, true, -1) * GrazeUp.settings.nutritionScalar;
            // berries and ambrosia can be ingested multiple times, we boost the plant's nutrition value to mimic that
            if (false == __instance.def.plant.HarvestDestroys) {
                baseNutrition += baseNutrition * GrazeUp.settings.nutritionRegrowBonus;
            }

            // if we're going to be eating something pointless, at least fill up the hunger meter a bit to prevent eating a whole lot of it
            if (baseNutrition <= 0f) {
                numTaken = 1;
                nutritionIngested = 0.1f;
                return false;
            }

            nutritionIngested = baseNutrition * (__instance.Growth - GrazeUp.settings.grazeRemainder);
            if (__instance.def.plant.HarvestDestroys && nutritionWanted > nutritionIngested) {
                if (ingester != null && GrazeUp.settings.destructiveGrazers.Contains(ingester.def.defName)) {
                    numTaken = 1;
                }
            }

            if (numTaken > 0) {
                nutritionIngested = baseNutrition * (__instance.Growth + GrazeUp.settings.nutritionDestroyBonus);
            }

            if (nutritionIngested > nutritionWanted) {
                nutritionIngested = nutritionWanted;
            }

            if (numTaken <= 0) {
                __instance.Growth -= nutritionIngested / baseNutrition;
                if (__instance.Map != null) {
                    __instance.Map.mapDrawer.MapMeshDirty(__instance.Position, MapMeshFlagDefOf.Things);
                }
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(Plant))]
    [HarmonyPatch("get_IngestibleNow")]
    class PatchPlant_GetIngestibleNow
    {
        static bool Prefix(
            Plant __instance,
            ref bool __result
        ) {
            __result = false;
            if (false == __instance.def.IsIngestible) {
                return false;
            }

            if (__instance.Growth < GrazeUp.settings.grazeMinimum) {
                return false;
            }

            if (__instance.IsBurning()) {
                return false;
            }

            __result = true;
            if (__instance.Spawned && false == GrazeUp.settings.grazeInSnow) {
                float snowOrSandDepth = Math.Max(__instance.Position.GetSnowDepth(__instance.Map), __instance.Position.GetSandDepth(__instance.Map));
                __result = snowOrSandDepth <= __instance.def.hideAtSnowOrSandDepth;
            }

            return false;
        }
    }
}
