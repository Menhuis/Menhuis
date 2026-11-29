using System.Linq;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace VoidEvents
{
    public class JobGiver_ContactColonist : ThinkNode_JobGiver
    {
        public override Job TryGiveJob(Pawn pawn)
        {
            var lordJob = pawn.GetLord()?.LordJob as LordJob_VoidContact;
            if (lordJob is null)
            {
                return null;
            }
            if (lordJob.contactee != null && lordJob.contactee.CurJobDef == VoidDefOf.Void_Contact)
            {
                return null;
            }
            var colonistToContact = pawn.Map.mapPawns.FreeColonistsSpawned.Where(x => pawn.CanReserveAndReach(x, PathEndMode.InteractionCell, Danger.Deadly));
            if (colonistToContact.TryRandomElement(out var colonist))
            {
                return JobMaker.MakeJob(VoidDefOf.Void_Contact, colonist);
            }
            return null;
        }
    }
}