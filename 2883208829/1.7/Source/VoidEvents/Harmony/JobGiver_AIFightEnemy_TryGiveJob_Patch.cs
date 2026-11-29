using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>
    /// Runs after the vanilla fight AI has picked a job for a V.O.I.D. pawn.
    /// Idle fighters look for a prisoner to take away before they give up and stand around, and badly hurt
    /// shooters may be sent to cover instead (see <see cref="VoidTactics"/>).
    /// </summary>
    [HarmonyPatch(typeof(JobGiver_AIFightEnemy), "TryGiveJob")]
    public static class JobGiver_AIFightEnemy_TryGiveJob_Patch
    {
        private static readonly JobGiver_TakeVoidPrisonerWhenClose takePrisoner = new JobGiver_TakeVoidPrisonerWhenClose();

        public static void Postfix(ref Job __result, Pawn pawn)
        {
            if (pawn.Faction?.def != VoidDefOf.RH_VOID)
            {
                return;
            }
            if (__result == null)
            {
                Job job = takePrisoner.TryIssueJobPackage(pawn, default).Job;
                if (job != null)
                {
                    __result = job;
                }
            }
            VoidTactics.Apply(pawn, ref __result);
        }
    }
}
