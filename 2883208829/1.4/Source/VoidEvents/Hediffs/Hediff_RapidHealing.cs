using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace VoidEvents
{
    public class Hediff_RapidHealing : Hediff_Regen
    {
        public int lastHarmTick;
        public override bool ShouldRemove => false;
        public override void Notify_PawnPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.Notify_PawnPostApplyDamage(dinfo, totalDamageDealt);
            lastHarmTick = Find.TickManager.TicksGame;
        }
        private static IEnumerable<HediffDef> InfectionList()
        {
            return DefDatabase<HediffDef>.AllDefs.Where((HediffDef hediff) => hediff.tendable && hediff.HasComp(typeof(HediffComp_TendDuration)) && hediff.HasComp(typeof(HediffComp_Immunizable)) && hediff.lethalSeverity > 0f);
        }
        public override void TryHealRandomPart()
        {
            base.TryHealRandomPart();
            for (int num = pawn.health.hediffSet.hediffs.Count - 1; num >= 0; num--)
            {
                var hediff = pawn.health.hediffSet.hediffs[num];
                if (InfectionList().Contains(hediff.def))
                {
                    pawn.health.hediffSet.hediffs.RemoveAt(num);
                }
            }
        }
        public override void Tick()
        {
            base.Tick();
            if (Find.TickManager.TicksGame < lastHarmTick + (2 * GenDate.TicksPerHour))
            {
                Severity = 0;
            }
            else
            {
                Severity = 1f;
            }

            if (Severity == 1f)
            {
                if (Find.TickManager.TicksGame % 240 == 0)
                {
                    var comp = Current.Game.GetComponent<VoidGameComp>();
                    comp.hediff_Regenerations.Add(this);
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastHarmTick, "lastHarmTick");
        }
    }
}