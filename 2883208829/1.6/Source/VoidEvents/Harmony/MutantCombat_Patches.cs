using HarmonyLib;
using RimWorld;
using Verse;

namespace VoidEvents
{
    /// <summary>Lets the monsters swing the body into their melee strikes.</summary>
    [HarmonyPatch(typeof(Verb_MeleeAttack), "TryCastShot")]
    public static class Verb_MeleeAttack_TryCastShot_Patch
    {
        public static void Postfix(Verb_MeleeAttack __instance, bool __result)
        {
            if (__result && __instance.CasterPawn is Mutant mutant)
            {
                mutant.Notify_Strike(__instance.CurrentTarget);
            }
        }
    }
}
