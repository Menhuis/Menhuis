using HarmonyLib;
using RimWorld;
using Verse;
using IsekaiLeveling.Abilities;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// Cosmetic half of Aura Pressure: makes a pressured pawn LOOK collapsed without being
    /// Downed.
    ///
    /// The functional incapacitation is a vanilla stun (see HediffComp_AuraPressureStun), which
    /// deliberately avoids the Downed flag so raids, quests, rescue jobs and capture all carry
    /// on as if nothing happened. But a stunned pawn is still drawn standing, which reads as
    /// "frozen in place" rather than "crushed". Overriding the posture restores the visual the
    /// old capMod version had.
    ///
    /// Posture is NOT purely cosmetic, despite the name: Verse.ShotReport.FactorFromPosture
    /// reads GetPosture and applies a 0.5x ranged hit-chance factor to a prone target beyond
    /// ~4.5 tiles. That is deliberate here — it matches what the old Downed implementation
    /// already did, so it is not a regression — but do not treat this patch as free.
    ///
    /// Only standing pawns are touched, so a pawn that is genuinely downed, in a bed, or laying
    /// for its own job keeps whatever posture it already had.
    /// </summary>
    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.GetPosture))]
    public static class Patch_AuraPressurePosture
    {
        static void Postfix(Pawn p, ref PawnPosture __result)
        {
            if (__result != PawnPosture.Standing) return;

            HediffDef def = AuraFeel.DownDef;
            if (def == null) return;

            var hediffSet = p?.health?.hediffSet;
            if (hediffSet == null) return;

            if (hediffSet.HasHediff(def))
                __result = PawnPosture.LayingOnGroundNormal;
        }
    }
}
