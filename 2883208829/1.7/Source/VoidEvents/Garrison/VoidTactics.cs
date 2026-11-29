using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>
    /// Fight-or-fall-back rules for V.O.I.D. soldiers.
    ///
    /// A badly hurt shooter no longer stands in the open trading shots until it drops. It runs to a spot the enemy
    /// cannot see, on its own side of the fight, bandages itself, holds there for a short while (still shooting at
    /// anything that walks into view) and then goes back in. Soldiers that are alone, armed for melee, or already
    /// in the enemy's face keep fighting as usual, so a base is never emptied by this.
    ///
    /// Everything here only ever replaces the job the vanilla fight AI has just chosen; if anything goes wrong the
    /// vanilla job is left alone, and after repeated errors the whole feature switches itself off for the session.
    /// </summary>
    public static class VoidTactics
    {
        private sealed class Retreat
        {
            public IntVec3 cell;
            public int startTick;
            public int holdUntil;
            public int nextAllowed;
            public int tendJobs;
            public int gotos;
        }

        /// <summary>Health below which a soldier pulls back.</summary>
        private const float HurtBelow = 0.45f;
        /// <summary>A soldier that is also bleeding badly pulls back from here.</summary>
        private const float BleedingHurtBelow = 0.75f;
        private const float BleedingRate = 0.6f;
        private const int SearchRadius = 12;
        /// <summary>No point turning your back on an enemy that is already this close.</summary>
        private const float MinEnemyDistance = 7f;
        private const float GiveUpEnemyDistance = 4f;
        private const float AllyRadius = 24f;
        private const int MinAllies = 2;
        private const int HoldTicks = 900;
        private const int CooldownTicks = 2400;
        private const int GiveUpAfterTicks = 600;
        private const int MaxFailures = 3;
        /// <summary>A run that needs more fresh orders than this is not working (blocked path, door, crowd): fight instead.</summary>
        private const int MaxGotos = 6;

        private static readonly Dictionary<int, Retreat> retreats = new Dictionary<int, Retreat>();
        private static readonly List<KeyValuePair<float, IntVec3>> scored = new List<KeyValuePair<float, IntVec3>>();
        private static int failures;

        /// <summary>Forget everything (new game / game loaded): the stored ticks belong to the previous session.</summary>
        public static void Reset()
        {
            retreats.Clear();
            scored.Clear();
        }

        /// <summary>Called after the vanilla fight AI has chosen a job for a V.O.I.D. pawn; may replace it.</summary>
        public static void Apply(Pawn pawn, ref Job job)
        {
            if (!VoidSettings.SmarterVoidTactics || failures >= MaxFailures)
            {
                return;
            }
            try
            {
                DoApply(pawn, ref job);
            }
            catch (Exception ex)
            {
                failures++;
                retreats.Remove(pawn.thingIDNumber);
                Log.Warning($"[V.O.I.D.] Tactics error ({failures}/{MaxFailures}), keeping the normal behaviour for this pawn: {ex}");
                if (failures >= MaxFailures)
                {
                    Log.Warning("[V.O.I.D.] Tactics switched off for the rest of this session.");
                }
            }
        }

        private static void DoApply(Pawn pawn, ref Job job)
        {
            if (!Eligible(pawn))
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            int id = pawn.thingIDNumber;
            retreats.TryGetValue(id, out Retreat retreat);

            if (retreat != null && now < retreat.holdUntil)
            {
                Job next = Continue(pawn, retreat, now);
                if (next != null)
                {
                    job = next;
                }
                return;
            }
            if (retreat != null)
            {
                if (now >= retreat.nextAllowed)
                {
                    retreats.Remove(id);
                }
                else
                {
                    return; // recovered or given up, and not allowed to run again just yet
                }
            }

            Thing enemy = pawn.mindState.enemyTarget;
            if (enemy == null || !enemy.Spawned || enemy.Map != pawn.Map || !IsHurt(pawn) || !ShootsFromRange(pawn))
            {
                return;
            }
            if ((pawn.Position - enemy.Position).LengthHorizontal < MinEnemyDistance)
            {
                return;
            }
            if (Allies(pawn, out IntVec3 alliesCentre) < MinAllies)
            {
                return;
            }

            if (retreats.Count > 256)
            {
                Prune(now);
            }
            IntVec3 cell = FindCover(pawn, enemy, alliesCentre);
            if (!cell.IsValid)
            {
                // Nowhere to hide. Do not search again for a little while.
                retreats[id] = new Retreat { cell = pawn.Position, startTick = now, holdUntil = 0, nextAllowed = now + 300 };
                return;
            }
            Retreat started = new Retreat { cell = cell, startTick = now, holdUntil = now + HoldTicks, nextAllowed = now + CooldownTicks };
            retreats[id] = started;
            job = GoTo(started);
        }

        private static Job Continue(Pawn pawn, Retreat retreat, int now)
        {
            Thing enemy = pawn.mindState.enemyTarget;
            if (enemy != null && enemy.Spawned && enemy.Map == pawn.Map
                && (pawn.Position - enemy.Position).LengthHorizontal < GiveUpEnemyDistance)
            {
                retreat.holdUntil = 0; // cornered: fight
                return null;
            }

            if ((pawn.Position - retreat.cell).LengthHorizontalSquared > 4f)
            {
                if (now > retreat.startTick + GiveUpAfterTicks || ++retreat.gotos > MaxGotos)
                {
                    retreat.holdUntil = 0; // could not get there
                    return null;
                }
                return GoTo(retreat);
            }

            if (retreat.tendJobs < 2 && pawn.health.HasHediffsNeedingTend())
            {
                retreat.tendJobs++;
                retreat.holdUntil = Mathf.Max(retreat.holdUntil, now + 780);
                return JobMaker.MakeJob(JobDefOf.TendPatient, pawn);
            }

            Job wait = JobMaker.MakeJob(JobDefOf.Wait_Combat);
            wait.expiryInterval = Mathf.Clamp(retreat.holdUntil - now, 30, 150);
            wait.checkOverrideOnExpire = true;
            return wait;
        }

        private static Job GoTo(Retreat retreat)
        {
            Job go = JobMaker.MakeJob(JobDefOf.Goto, retreat.cell);
            go.locomotionUrgency = LocomotionUrgency.Sprint;
            go.expiryInterval = 300;
            go.checkOverrideOnExpire = true;
            return go;
        }

        // ------------------------------------------------------------------ rules

        private static bool Eligible(Pawn pawn)
        {
            if (!pawn.Spawned || pawn.Dead || pawn.Downed || !pawn.RaceProps.Humanlike)
            {
                return false;
            }
            Faction faction = pawn.Faction;
            if (faction == null || faction.def != VoidDefOf.RH_VOID || faction.IsPlayer)
            {
                return false;
            }
            if (pawn.IsPrisoner || pawn.InMentalState || pawn.mindState == null || pawn.jobs == null || pawn.equipment == null)
            {
                return false;
            }
            if (pawn.carryTracker != null && pawn.carryTracker.CarriedThing != null)
            {
                return false;
            }
            // The Undying come back anyway.
            if (pawn.kindDef != null && pawn.kindDef.defName == "RH_VOID_Undying")
            {
                return false;
            }
            return pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving);
        }

        private static bool IsHurt(Pawn pawn)
        {
            float health = pawn.health.summaryHealth.SummaryHealthPercent;
            if (health < HurtBelow)
            {
                return true;
            }
            return health < BleedingHurtBelow && pawn.health.hediffSet.BleedRateTotal > BleedingRate;
        }

        private static bool ShootsFromRange(Pawn pawn)
        {
            ThingWithComps weapon = pawn.equipment.Primary;
            return weapon != null && weapon.def.IsRangedWeapon;
        }

        /// <summary>Number of able allies close by, and the middle of where they stand.</summary>
        private static int Allies(Pawn pawn, out IntVec3 centre)
        {
            int count = 0;
            long sumX = 0;
            long sumZ = 0;
            List<Pawn> pawns = pawn.Map.mapPawns.SpawnedPawnsInFaction(pawn.Faction);
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn other = pawns[i];
                if (other == pawn || other.Downed || other.Dead || other.IsPrisoner)
                {
                    continue;
                }
                if (!other.Position.InHorDistOf(pawn.Position, AllyRadius))
                {
                    continue;
                }
                count++;
                sumX += other.Position.x;
                sumZ += other.Position.z;
            }
            centre = count > 0 ? new IntVec3((int)(sumX / count), 0, (int)(sumZ / count)) : pawn.Position;
            return count;
        }

        /// <summary>A cell the threat cannot see that is further from it than the pawn is now, preferably near friends.</summary>
        private static IntVec3 FindCover(Pawn pawn, Thing threat, IntVec3 alliesCentre)
        {
            Map map = pawn.Map;
            IntVec3 from = pawn.Position;
            IntVec3 threatCell = threat.Position;
            float currentDistance = (from - threatCell).LengthHorizontal;

            scored.Clear();
            foreach (IntVec3 c in GenRadial.RadialCellsAround(from, SearchRadius, true))
            {
                if (!c.InBounds(map) || !c.Standable(map) || c.GetFirstPawn(map) != null)
                {
                    continue;
                }
                float away = (c - threatCell).LengthHorizontal;
                if (away < currentDistance + 2f)
                {
                    continue;
                }
                if (GenSight.LineOfSight(threatCell, c, map))
                {
                    continue;
                }
                float score = away - 0.8f * (c - from).LengthHorizontal - 0.4f * (c - alliesCentre).LengthHorizontal;
                scored.Add(new KeyValuePair<float, IntVec3>(score, c));
            }
            if (scored.Count == 0)
            {
                return IntVec3.Invalid;
            }
            scored.Sort((a, b) => b.Key.CompareTo(a.Key));

            int tries = Mathf.Min(6, scored.Count);
            for (int i = 0; i < tries; i++)
            {
                IntVec3 c = scored[i].Value;
                if (pawn.CanReach(c, PathEndMode.OnCell, Danger.Some))
                {
                    return c;
                }
            }
            return IntVec3.Invalid;
        }

        private static void Prune(int now)
        {
            List<int> finished = null;
            foreach (KeyValuePair<int, Retreat> entry in retreats)
            {
                if (entry.Value.nextAllowed <= now)
                {
                    (finished ?? (finished = new List<int>())).Add(entry.Key);
                }
            }
            if (finished != null)
            {
                foreach (int id in finished)
                {
                    retreats.Remove(id);
                }
            }
        }
    }
}
