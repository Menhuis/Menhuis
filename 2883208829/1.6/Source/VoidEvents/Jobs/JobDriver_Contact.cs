using System.Collections.Generic;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace VoidEvents
{
    public class JobDriver_Contact : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job);
        }

        private bool PawnIsVoid => pawn.Faction != null && pawn.Faction.def == VoidDefOf.RH_VOID;

        private Pawn Contacter => PawnIsVoid ? pawn : TargetA.Pawn;

        private Pawn Contactee => PawnIsVoid ? TargetA.Pawn : pawn;

        public override IEnumerable<Toil> MakeNewToils()
        {
            // The V.O.I.D. side is the "contacter"; whoever walks up to them is the "contactee".
            this.FailOn(delegate
            {
                var contacter = Contacter;
                if (contacter == null || contacter.Dead || !(contacter.GetLord()?.LordJob is LordJob_VoidContact lordJob))
                {
                    return true;
                }
                return lordJob.contactee != null && lordJob.contactee != Contactee;
            });
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return new Toil
            {
                initAction = delegate
                {
                    var contacter = Contacter;
                    if (contacter == null)
                    {
                        return;
                    }
                    var node = new DiaNode(VoidDefOf.VoidContact.voidStartingText);
                    Find.WindowStack.Add(new Dialog_VoidContact(contacter, node));
                }
            };
        }
    }
}