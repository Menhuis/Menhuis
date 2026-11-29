using HarmonyLib;
using Verse;

namespace VoidEvents
{
    /// <summary>Camera+ does not draw its pawn dot for Stalkers (optional integration).</summary>
    [StaticConstructorOnStartup]
    public static class ShouldShowDotPatch
    {
        static ShouldShowDotPatch()
        {
            var method = AccessTools.Method("CameraPlus.Tools:ShouldShowDot");
            if (method != null)
            {
                VoidMod.harmony.Patch(method, postfix: new HarmonyMethod(typeof(ShouldShowDotPatch), nameof(Postfix)));
            }
        }

        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (pawn.kindDef == VoidDefOf.RH_DF2_Stalker)
            {
                __result = false;
            }
        }
    }
}
