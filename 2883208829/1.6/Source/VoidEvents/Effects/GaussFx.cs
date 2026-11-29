using RimWorld;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    /// <summary>Particle effects for the Gauss rifle: muzzle blast, a tracer streak behind the slug, and the impact.</summary>
    public static class GaussFx
    {
        private static readonly Color Violet = new Color(0.75f, 0.55f, 1f, 1f);
        private static readonly Color Smoulder = new Color(0.42f, 0.27f, 0.62f, 0.5f);

        public static void Muzzle(Verb verb)
        {
            Thing caster = verb.Caster;
            Map map = caster?.Map;
            if (map == null || !VoidSettings.GaussEffects || !MutantFx.NearView(map, caster.Position, 12))
            {
                return;
            }
            Vector3 pos = caster.DrawPos;
            Vector3 aim = verb.CurrentTarget.CenterVector3 - pos;
            aim.y = 0f;
            float len = aim.magnitude;
            if (len < 0.1f)
            {
                return;
            }
            Vector3 dir = aim / len;
            float angle = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 muzzle = pos + dir * 0.95f;

            MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussFlash, muzzle, Rand.Range(2.4f, 3.1f), 0f, 0f, 0f, null);
            MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussGlow, muzzle, Rand.Range(3.2f, 4f), 0f, 0f, 0f, null);
            MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussRing, muzzle + dir * 0.4f, 0.6f, 0f, 0f, 0f, null);
            for (int i = 0; i < 7; i++)
            {
                MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussSpark, muzzle, Rand.Range(0.35f, 0.65f),
                    angle + Rand.Range(-22f, 22f), Rand.Range(5f, 15f), 0f, null);
            }
            MutantFx.Puff(map, muzzle + dir * 0.5f, 0.9f, new Color(0.7f, 0.65f, 0.8f, 0.45f));
            MutantFx.Sound("RH_Fx_GaussMuzzle", caster.Position, map, 1f, false);
        }

        /// <summary>A short glowing streak left in the slug's wake.</summary>
        public static void Trail(Map map, Vector3 at, int tick)
        {
            if (map == null || !VoidSettings.GaussEffects)
            {
                return;
            }
            MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussGlow, at, 0.85f, 0f, 0f, 0f, null);
            if (tick % 3 == 0)
            {
                MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussSpark, at, Rand.Range(0.25f, 0.4f),
                    Rand.Range(0f, 360f), Rand.Range(0.4f, 1.4f), 0f, null);
            }
        }

        /// <summary>
        /// Where the slug lands: a bright flash, a purple fireball with a white-hot core, a shower of sparks and embers.
        /// This is only a visual; the slug itself still does its normal bullet damage and nothing explodes.
        /// </summary>
        public static void Impact(Map map, Vector3 at, Vector3 travel, bool solid)
        {
            if (map == null || !VoidSettings.GaussEffects || !MutantFx.NearView(map, at.ToIntVec3(), 14))
            {
                return;
            }
            Vector3 flat = new Vector3(travel.x, 0f, travel.z);
            float back = flat.magnitude > 0.01f ? Mathf.Atan2(-flat.x, -flat.z) * Mathf.Rad2Deg : Rand.Range(0f, 360f);

            MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussFlash, at, Rand.Range(2.6f, 3.4f), 0f, 0f, 0f, null);
            MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussGlow, at, Rand.Range(3.6f, 4.6f), 0f, 0f, 0f, null);
            MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussRing, at, 0.7f, 0f, 0f, 0f, null);

            Fireball(map, at);

            // Sparks: some thrown out all round, more back along the way the slug came.
            for (int i = 0; i < 10; i++)
            {
                Streak(map, VoidFxDefOf.RH_Fleck_GaussSpark, at, Rand.Range(0.5f, 0.9f), Rand.Range(0f, 360f), Rand.Range(5f, 14f));
            }
            for (int i = 0; i < 12; i++)
            {
                Streak(map, VoidFxDefOf.RH_Fleck_GaussSpark, at, Rand.Range(0.5f, 1f), back + Rand.Range(-70f, 70f), Rand.Range(7f, 17f));
            }
            // Glowing embers that drift out and die more slowly than the sparks.
            for (int i = 0; i < 8; i++)
            {
                MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussEmber, at, Rand.Range(0.22f, 0.45f),
                    Rand.Range(0f, 360f), Rand.Range(1.5f, 6f), 0f, null);
            }
            // A dark violet haze left behind by the fireball.
            MutantFx.Puff(map, at, Rand.Range(1.5f, 2f), Smoulder);

            if (solid)
            {
                for (int i = 0; i < 5; i++)
                {
                    MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_GaussChip, at, Rand.Range(0.3f, 0.55f),
                        back + Rand.Range(-90f, 90f), Rand.Range(2f, 7f), Rand.Range(-300f, 300f), null);
                }
                MutantFx.Puff(map, at, 1.4f, MutantFx.DustColor);
            }
            MutantFx.Sound("RH_Fx_GaussImpact", at.ToIntVec3(), map, 1f, false);
        }

        /// <summary>
        /// The fireball: a big ball and a smaller one on top for the bright middle, then a few lobes spread around so the
        /// outline boils instead of being one round sprite. Each grows and fades on its own.
        /// </summary>
        private static void Fireball(Map map, Vector3 at)
        {
            FleckDef ball = VoidFxDefOf.RH_Fleck_GaussFireball;
            MutantFx.Fleck(map, ball, at, Rand.Range(1.5f, 1.9f), 0f, 0f, Rand.Range(-40f, 40f), null);
            MutantFx.Fleck(map, ball, at, Rand.Range(0.95f, 1.25f), 0f, 0f, Rand.Range(-60f, 60f), null);
            for (int i = 0; i < 4; i++)
            {
                Vector3 spot = MutantFx.Around(at, 0.5f);
                MutantFx.Fleck(map, ball, spot, Rand.Range(0.7f, 1.2f), Rand.Range(0f, 360f), Rand.Range(0.4f, 1.6f), Rand.Range(-90f, 90f), null);
            }
        }

        /// <summary>A spark: a thin streak that points the way it is flying. <paramref name="angle"/> is a compass angle.</summary>
        private static void Streak(Map map, FleckDef def, Vector3 at, float length, float angle, float speed)
        {
            if (map == null || def == null || !at.ShouldSpawnMotesAt(map))
            {
                return;
            }
            FleckCreationData data = FleckMaker.GetDataStatic(at, map, def, length);
            data.rotation = angle - 90f; // the streak lies along the picture's own x axis
            data.rotationRate = 0f;
            data.velocityAngle = angle;
            data.velocitySpeed = speed;
            map.flecks.CreateFleck(data);
        }
    }

    /// <summary>The Gauss rifle's shot: a normal shot plus the muzzle effects.</summary>
    public class Verb_ShootGauss : Verb_Shoot
    {
        public override bool TryCastShot()
        {
            bool fired = base.TryCastShot();
            if (fired)
            {
                GaussFx.Muzzle(this);
            }
            return fired;
        }
    }

    /// <summary>The Gauss rifle's slug: leaves a glowing streak and bursts into sparks where it lands.</summary>
    public class Projectile_Gauss : Bullet
    {
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            // Out of sight the projectile only updates now and then; nobody would see the streak.
            if (delta == 1 && Spawned && !landed)
            {
                GaussFx.Trail(Map, ExactPosition, thingIDNumber + (Find.TickManager.TicksGame));
            }
        }

        public override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Vector3 at = ExactPosition;
            Vector3 travel = at - origin;
            bool solid = hitThing == null || hitThing is Building;
            base.Impact(hitThing, blockedByShield);
            GaussFx.Impact(map, at, travel, solid);
        }
    }
}
