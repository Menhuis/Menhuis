using HarmonyLib;
using RimWorld;

namespace GrazeUp.Patch
{
    [HarmonyPatch(typeof(PlantProperties))]
    [HarmonyPatch("get_LifespanDays")]
    class PatchPlantProperties_GetLifespanDays
    {
        static float Postfix(
            float value
        ) {
            float modified = value * GrazeUp.settings.lifespanScalar;
            if (value > 1f && modified < GrazeUp.settings.lifespanFloor) {
                modified += (GrazeUp.settings.lifespanFloor - modified) * 0.5f;
            }

            return modified;
        }
    }
}
