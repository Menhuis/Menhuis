using HarmonyLib;
using Verse;

namespace VoidEvents
{
    /// <summary>Pawn kinds with the SpaceProtection extension always carry the space protection hediff.</summary>
    [HarmonyPatch(typeof(Pawn), "SpawnSetup")]
    class SpawnSetup_Patch
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance.kindDef.HasModExtension<SpaceProtection>() && __instance.health.hediffSet.GetFirstHediffOfDef(VoidDefOf.Void_SpaceProtection) == null)
            {
                __instance.health.AddHediff(HediffMaker.MakeHediff(VoidDefOf.Void_SpaceProtection, __instance));
            }
        }
    }
}
