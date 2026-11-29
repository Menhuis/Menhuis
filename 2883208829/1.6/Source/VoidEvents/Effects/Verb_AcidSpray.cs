using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    /// <summary>
    /// The Mother's acid vomit. A cone of acid that sweeps across the target while the burst lasts. It burns and
    /// soaks everything hostile in its way, sets pawns alight, melts buildings and leaves residue on the floor.
    /// </summary>
    public class Verb_AcidSpray : Verb
    {
        private const float Sweep = 14f;
        private const float PawnDamage = 5.5f;
        private const float BuildingDamage = 6f;

        private static readonly HashSet<IntVec3> cells = new HashSet<IntVec3>();
        private static readonly HashSet<Thing> hit = new HashSet<Thing>();
        private static readonly List<Thing> here = new List<Thing>();

        private bool flip;

        /// <summary>The base verb fires one shot per burst; the spray is a burst of many short pulses.</summary>
        public override int ShotsPerBurst => Mathf.Max(1, verbProps.burstShotCount);

        public override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            if (caster == null || !caster.Spawned || !currentTarget.IsValid)
            {
                return false;
            }
            Map map = caster.Map;
            int shot = ShotsPerBurst - burstShotsLeft;
            if (shot <= 0)
            {
                flip = Rand.Bool;
                // Cool down from the moment it starts, so a burst that is cut short (stun, death of the target)
                // cannot be followed by another one straight away.
                (caster as Mutant)?.Notify_SprayStarted(ShotsPerBurst * Mathf.Max(1, verbProps.ticksBetweenBurstShots) + Rand.Range(780, 1320));
            }

            // Aim at the target, with the stream swinging across it.
            Vector3 origin = caster.DrawPos;
            Vector3 toTarget = currentTarget.CenterVector3 - origin;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 dir = distance > 0.2f ? toTarget / distance : caster.Rotation.FacingCell.ToVector3();
            float progress = ShotsPerBurst > 1 ? shot / (float)(ShotsPerBurst - 1) : 0.5f;
            float swing = Mathf.Lerp(-Sweep, Sweep, flip ? 1f - progress : progress) + Rand.Range(-2.5f, 2.5f);
            dir = Rotate(dir, swing);

            float mouth = Mathf.Max(1.2f, (caster as Mutant)?.bodyWidth * 0.3f ?? 1.2f);
            Vector3 start = origin + dir * mouth;
            float length = Mathf.Clamp(distance + 1.5f, 4f, verbProps.range + 1f) - mouth;

            // The stream stops at the first thing it cannot pass.
            IntVec3 blocked = IntVec3.Invalid;
            float reach = length;
            for (float d = 0.5f; d <= length; d += 0.5f)
            {
                IntVec3 c = (start + dir * d).ToIntVec3();
                if (!c.InBounds(map))
                {
                    reach = d;
                    break;
                }
                if (!c.CanBeSeenOver(map))
                {
                    reach = d;
                    blocked = c;
                    break;
                }
            }

            Hurt(caster, map, start, dir, reach, blocked);
            if (MutantFx.NearView(map, caster.Position, 16))
            {
                Show(map, start, dir, reach, shot);
            }

            if (caster is Mutant mutant)
            {
                mutant.Notify_SprayShot(dir);
                if (burstShotsLeft <= 1)
                {
                    mutant.Notify_SprayFinished(Rand.Range(780, 1320));
                }
            }
            lastShotTick = Find.TickManager.TicksGame;
            return true;
        }

        // ------------------------------------------------------------------ damage

        private void Hurt(Pawn caster, Map map, Vector3 start, Vector3 dir, float reach, IntVec3 blocked)
        {
            cells.Clear();
            hit.Clear();

            for (float d = 0.5f; d <= reach + 0.01f; d += 0.5f)
            {
                Vector3 p = start + dir * d;
                float width = 0.5f + 0.1f * d;
                int r = Mathf.CeilToInt(width);
                IntVec3 centre = p.ToIntVec3();
                for (int x = -r; x <= r; x++)
                {
                    for (int z = -r; z <= r; z++)
                    {
                        IntVec3 c = new IntVec3(centre.x + x, 0, centre.z + z);
                        if (!c.InBounds(map))
                        {
                            continue;
                        }
                        float cx = c.x + 0.5f - p.x;
                        float cz = c.z + 0.5f - p.z;
                        if (cx * cx + cz * cz <= width * width && (c.CanBeSeenOver(map) || c == blocked))
                        {
                            cells.Add(c);
                        }
                    }
                }
            }

            float angle = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            foreach (IntVec3 c in cells)
            {
                here.Clear();
                here.AddRange(map.thingGrid.ThingsListAtFast(c));
                for (int i = 0; i < here.Count; i++)
                {
                    Thing thing = here[i];
                    if (thing == caster || thing.Destroyed || !hit.Add(thing))
                    {
                        continue;
                    }
                    if (thing is Pawn pawn)
                    {
                        if (!pawn.Dead && pawn.HostileTo(caster))
                        {
                            Burn(pawn, caster, angle);
                        }
                    }
                    else if (thing is Building building && building.def.useHitPoints && building.HostileTo(caster))
                    {
                        building.TakeDamage(new DamageInfo(VoidFxDefOf.RH_Damage_AcidVomit, BuildingDamage, 0.4f, angle, caster));
                    }
                }

                if (Rand.Chance(0.10f) && c.Walkable(map))
                {
                    FilthMaker.TryMakeFilth(c, map, VoidFxDefOf.RH_Filth_AcidResidue, 1);
                }
            }
            here.Clear();
        }

        private static void Burn(Pawn pawn, Pawn caster, float angle)
        {
            pawn.TakeDamage(new DamageInfo(VoidFxDefOf.RH_Damage_AcidVomit, PawnDamage * Rand.Range(0.8f, 1.2f), 0.35f, angle, caster));
            if (!pawn.Dead && !pawn.Destroyed && Rand.Chance(FireUtility.ChanceToAttachFireFromEvent(pawn) * 0.5f))
            {
                FireUtility.TryAttachFire(pawn, 0.5f, caster);
            }
        }

        // ------------------------------------------------------------------ looks

        private static void Show(Map map, Vector3 start, Vector3 dir, float reach, int shot)
        {
            float angle = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            // The jet itself: tongues of green fire thrown out along the stream.
            for (int i = 0; i < 7; i++)
            {
                float speed = Rand.Range(0.5f, 1f) * reach / 0.55f;
                Vector3 at = start + dir * Rand.Range(0f, 0.8f) + Perp(dir) * Rand.Range(-0.2f, 0.2f);
                MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_AcidFlame, at, Rand.Range(0.9f, 1.5f),
                    angle + Rand.Range(-5f, 5f), speed, Rand.Range(-60f, 60f), null);
            }
            for (int i = 0; i < 2; i++)
            {
                MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_AcidGlow, start + dir * Rand.Range(0.3f, 1.6f), Rand.Range(2.2f, 3.2f),
                    angle, Rand.Range(1.5f, 5f), 0f, null);
            }
            for (int i = 0; i < 3; i++)
            {
                MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_AcidDrop, start + dir * Rand.Range(0f, 1f), Rand.Range(0.35f, 0.6f),
                    angle + Rand.Range(-22f, 22f), Rand.Range(0.4f, 0.9f) * reach / 0.7f, Rand.Range(-90f, 90f), null);
            }
            if (shot % 2 == 0)
            {
                MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_AcidSmoke, start + dir * Rand.Range(0.5f, reach * 0.6f), Rand.Range(1.4f, 2.2f),
                    angle + Rand.Range(-25f, 25f), Rand.Range(0.8f, 2.2f), Rand.Range(-20f, 20f), null);
            }

            // Where it lands.
            Vector3 end = start + dir * reach;
            MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_AcidGlow, end, Rand.Range(2.4f, 3.4f), 0f, 0f, 0f, null);
            if (shot % 3 == 0)
            {
                MutantFx.Fleck(map, VoidFxDefOf.RH_Fleck_AcidSmoke, end + MutantFx.Around(Vector3.zero, 0.6f), Rand.Range(1.6f, 2.4f),
                    Rand.Range(0f, 360f), Rand.Range(0.3f, 0.9f), Rand.Range(-15f, 15f), null);
                MutantFx.Sound("RH_Fx_AcidHit", end.ToIntVec3(), map);
            }
            if (shot % 7 == 0)
            {
                MutantFx.Sound("RH_Fx_AcidSpray", start.ToIntVec3(), map);
            }
        }

        private static Vector3 Rotate(Vector3 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r);
            float s = Mathf.Sin(r);
            return new Vector3(v.x * c + v.z * s, 0f, -v.x * s + v.z * c);
        }

        private static Vector3 Perp(Vector3 v)
        {
            return new Vector3(-v.z, 0f, v.x);
        }
    }
}
