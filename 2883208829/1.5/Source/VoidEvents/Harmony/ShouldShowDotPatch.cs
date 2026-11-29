using HarmonyLib;
using System.Reflection;
using Verse;

namespace VoidEvents
{
    [StaticConstructorOnStartup]
    public static class ShouldShowDotPatch
    {
        static ShouldShowDotPatch()
        {
            if (Prepare())
            {
                VoidMod.harmony.Patch(method, postfix: new HarmonyMethod(AccessTools.Method(typeof(ShouldShowDotPatch), nameof(Postfix))));
            }
        }
        public static MethodBase method;
        public static bool Prepare()
        {
            method = AccessTools.Method("CameraPlus.Tools:ShouldShowDot");
            return method != null;
        }
        public static MethodBase TargetMethod()
        {
            return method;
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