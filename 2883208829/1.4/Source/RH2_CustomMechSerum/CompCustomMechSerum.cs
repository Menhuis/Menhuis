using RimWorld;
using System.Text;
using Verse;

namespace RH2_CustomMechSerum
{
    public class CompProperties_CustomMechSerum : CompProperties_UseEffect
    {
        public IntRange countOfInjuriesToFix;
        public CompProperties_CustomMechSerum()
        {
            this.compClass = typeof(CompCustomMechSerum);
        }
    }

    public class CompCustomMechSerum : CompUseEffect
    {
        public new CompProperties_CustomMechSerum Props => props as CompProperties_CustomMechSerum;
        public override void DoEffect(Pawn usedBy)
        {
            var count = Props.countOfInjuriesToFix.RandomInRange;
            base.DoEffect(usedBy);
            for (var i = 0; i < count; i++)
            {
                HealthUtility.FixWorstHealthCondition(usedBy);
            }
        }
    }
}
