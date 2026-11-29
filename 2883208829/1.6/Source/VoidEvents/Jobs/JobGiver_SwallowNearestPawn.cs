using RimWorld;
using Verse;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>A monster with room left swallows a nearby downed enemy or enemy corpse.</summary>
    public class JobGiver_SwallowNearestPawn : ThinkNode_JobGiver
    {
        private const float SearchRadius = 10f;

        public override Job TryGiveJob(Pawn pawn)
        {
            var comp = pawn.GetComp<CompSwallowedItems>();
            if (comp == null || comp.innerContainer.Count >= comp.Props.maxSwallowedItems)
            {
                return null;
            }

            Thing target = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map,
                ThingRequest.ForGroup(ThingRequestGroup.Pawn), PathEndMode.OnCell, TraverseParms.For(pawn), SearchRadius,
                x => x is Pawn victim && victim.HostileTo(pawn) && victim.Downed && pawn.CanReserveAndReach(x, PathEndMode.OnCell, Danger.Deadly));
            if (target == null)
            {
                target = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map,
                    ThingRequest.ForGroup(ThingRequestGroup.Corpse), PathEndMode.OnCell, TraverseParms.For(pawn), SearchRadius,
                    x => x is Corpse corpse && corpse.InnerPawn.Faction != null && pawn.HostileTo(corpse.InnerPawn.Faction)
                        && pawn.CanReserveAndReach(x, PathEndMode.OnCell, Danger.Deadly));
            }
            return target == null ? null : JobMaker.MakeJob(VoidDefOf.Void_SwallowTarget, target);
        }
    }
}
