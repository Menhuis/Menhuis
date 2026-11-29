using Verse;
using RimWorld;
using Verse.AI.Group;

namespace VoidEvents
{
	public class DeathActionWorker_NoFireExplosion : DeathActionWorker
	{
		public override RulePackDef DeathRules => RulePackDefOf.Transition_DiedExplosive;
		public override bool DangerousInMelee => true;

        public override void PawnDied(Corpse corpse, Lord prevLord)
        {
            GenExplosion.DoExplosion(radius: 1f, center: corpse.Position, map: corpse.Map, damType: DamageDefOf.Bomb, instigator: corpse.InnerPawn, chanceToStartFire: 0);
        }
	}
}