using RimWorld;
using Verse;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>Takes a nearby V.O.I.D. prisoner out of the colony's cells: carry them off if downed, otherwise let them out.</summary>
    public class JobGiver_TakeVoidPrisonerWhenClose : ThinkNode_JobGiver
    {
        private const float MaxDistanceSquared = 30f * 30f;

        public override Job TryGiveJob(Pawn pawn)
        {
            // Cheap checks first: this runs for every idle V.O.I.D. pawn.
            Pawn prisoner = FindPrisoner(pawn);
            if (prisoner == null || !RCellFinder.TryFindBestExitSpot(pawn, out IntVec3 exitSpot))
            {
                return null;
            }

            if (prisoner.Downed)
            {
                Job steal = JobMaker.MakeJob(JobDefOf.Steal);
                steal.targetA = prisoner;
                steal.locomotionUrgency = LocomotionUrgency.Jog;
                steal.targetB = exitSpot;
                steal.count = 1;
                return steal;
            }

            if (!RCellFinder.TryFindPrisonerReleaseCell(prisoner, pawn, out IntVec3 releaseCell))
            {
                return null;
            }
            Job release = JobMaker.MakeJob(VoidDefOf.Void_ReleasePrisoner, prisoner, releaseCell);
            release.count = 1;
            return release;
        }

        private static Pawn FindPrisoner(Pawn pawn)
        {
            var prisoners = pawn.Map.mapPawns.PrisonersOfColony;
            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn candidate = prisoners[i];
                if (candidate.Faction == pawn.Faction
                    && candidate.guest.PrisonerIsSecure
                    && candidate.Position.DistanceToSquared(pawn.Position) < MaxDistanceSquared
                    && pawn.CanReserveAndReach(candidate, PathEndMode.Touch, Danger.Deadly))
                {
                    return candidate;
                }
            }
            return null;
        }
    }
}
