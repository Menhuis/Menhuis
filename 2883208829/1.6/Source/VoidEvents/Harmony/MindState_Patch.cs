using HarmonyLib;
using Verse.AI;

namespace VoidEvents
{
    [HarmonyPatch(typeof(Pawn_MindState))]
    [HarmonyPatch("StartFleeingBecauseOfPawnAction")]
    internal static class DisableMutantFlee
    {
        private static bool Prefix(Pawn_MindState __instance)
        {
            if (__instance.pawn is Mutant)
            {
                return false;
            }
            else
            {
                return true;
            }
        }
    }
}