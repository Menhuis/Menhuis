using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>A terminal N-4 host that has died and is changing.</summary>
    public class MutationJob : IExposable
    {
        public Pawn pawn;
        public PawnKindDef kind;
        public int duration = 420;
        public int ticks;
        public int waited;
        public float baseAngle = float.NaN;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn", saveDestroyedThings: true);
            Scribe_Defs.Look(ref kind, "kind");
            Scribe_Values.Look(ref duration, "duration", 420);
            Scribe_Values.Look(ref ticks, "ticks");
            Scribe_Values.Look(ref waited, "waited");
        }
    }

    /// <summary>
    /// Plays out and finishes the change of a dead N-4 host into a monster: the corpse starts to shake,
    /// swells and leaks, and then bursts open and the monster climbs out.
    /// </summary>
    public class N4Rebirth : GameComponent
    {
        private const int WaitLimit = GenDate.TicksPerDay * 3;

        private List<MutationJob> jobs = new List<MutationJob>();
        private bool wigglerFailed;

        public N4Rebirth()
        {
        }

        public N4Rebirth(Game game)
        {
        }

        public static void BeginMutation(Pawn pawn, HediffCompProperties_N4Infection props)
        {
            var self = Current.Game?.GetComponent<N4Rebirth>();
            if (self == null || pawn == null)
            {
                return;
            }
            for (int i = 0; i < self.jobs.Count; i++)
            {
                if (self.jobs[i].pawn == pawn)
                {
                    return; // died once, announced twice
                }
            }
            var kind = PickKind(props);
            if (kind == null)
            {
                return;
            }
            self.jobs.Add(new MutationJob { pawn = pawn, kind = kind, duration = Mathf.Max(60, props.mutationTicks) });
        }

        private static PawnKindDef PickKind(HediffCompProperties_N4Infection props)
        {
            if (props.mutations == null)
            {
                return null;
            }
            float total = 0f;
            for (int i = 0; i < props.mutations.Count; i++)
            {
                if (props.mutations[i]?.kind != null)
                {
                    total += Mathf.Max(0f, props.mutations[i].weight);
                }
            }
            if (total <= 0f)
            {
                return null;
            }
            float roll = Rand.Value * total;
            for (int i = 0; i < props.mutations.Count; i++)
            {
                var option = props.mutations[i];
                if (option?.kind == null)
                {
                    continue;
                }
                roll -= Mathf.Max(0f, option.weight);
                if (roll <= 0f)
                {
                    return option.kind;
                }
            }
            return props.mutations[props.mutations.Count - 1].kind;
        }

        public override void GameComponentTick()
        {
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                var job = jobs[i];
                var corpse = job.pawn?.Corpse;
                if (job.kind == null || corpse == null || corpse.Destroyed)
                {
                    jobs.RemoveAt(i);
                    continue;
                }
                if (!corpse.Spawned)
                {
                    // Being carried, in a freezer or a grave: the change waits until it is out in the open.
                    if (++job.waited > WaitLimit)
                    {
                        jobs.RemoveAt(i);
                    }
                    continue;
                }
                job.ticks++;
                Animate(corpse, job);
                if (job.ticks >= job.duration)
                {
                    jobs.RemoveAt(i);
                    try
                    {
                        Burst(corpse, job);
                    }
                    catch (System.Exception ex)
                    {
                        Log.Error($"[V.O.I.D.] The change of {job.pawn?.LabelShortCap} failed: {ex}");
                    }
                }
            }
        }

        private void Animate(Corpse corpse, MutationJob job)
        {
            var map = corpse.Map;
            var loc = corpse.DrawPos;
            float p = job.ticks / (float)job.duration;

            Shake(corpse, job, Mathf.Lerp(1.5f, 16f, p * p));

            if (job.ticks % 14 == 0)
            {
                MutantFx.Puff(map, MutantFx.Around(loc, 0.7f), Rand.Range(0.5f, 1.0f), Rand.Chance(0.5f) ? MutantFx.BloodColor : MutantFx.IchorColor);
            }
            if (p > 0.25f && job.ticks % 45 == 0)
            {
                MutantFx.Blood(map, corpse.Position, 1);
                MutantFx.Smoke(map, MutantFx.Around(loc, 0.6f), 0.9f);
            }
            if (p > 0.55f && job.ticks % 20 == 0)
            {
                // The body swells and strains: wet bursts around it.
                MutantFx.Puff(map, MutantFx.Around(loc, 1.2f), Rand.Range(1.0f, 1.8f), MutantFx.IchorColor);
                MutantFx.Ichors(map, corpse.Position, 1);
            }
            if (job.ticks == Mathf.RoundToInt(job.duration * 0.5f))
            {
                MutantFx.Sound("Hive_Spawn", corpse.Position, map);
            }
        }

        private void Shake(Corpse corpse, MutationJob job, float amplitude)
        {
            if (wigglerFailed)
            {
                return;
            }
            try
            {
                var wiggler = corpse.InnerPawn.Drawer.renderer.wiggler;
                if (float.IsNaN(job.baseAngle))
                {
                    job.baseAngle = wiggler.downedAngle;
                }
                wiggler.SetToCustomRotation(job.baseAngle + Rand.Range(-amplitude, amplitude));
            }
            catch (System.Exception)
            {
                wigglerFailed = true; // cosmetic only; carry on without it
            }
        }

        private static void Burst(Corpse corpse, MutationJob job)
        {
            var map = corpse.Map;
            var cell = corpse.Position;
            var loc = corpse.DrawPos;
            string name = job.pawn.LabelShortCap;

            for (int i = 0; i < 16; i++)
            {
                MutantFx.Puff(map, MutantFx.Around(loc, 2.0f), Rand.Range(1.2f, 2.6f), i % 3 == 0 ? MutantFx.BloodColor : MutantFx.IchorColor);
            }
            for (int i = 0; i < 6; i++)
            {
                MutantFx.Blood(map, cell + GenRadial.RadialPattern[Rand.RangeInclusive(0, 20)], 1);
                MutantFx.Ichors(map, cell + GenRadial.RadialPattern[Rand.RangeInclusive(0, 20)], 1);
            }
            MutantFx.Sound("Hive_Spawn", cell, map);
            if (map == Find.CurrentMap)
            {
                Find.CameraDriver.shaker.DoShake(0.6f);
            }

            // Whatever the host was carrying stays behind.
            corpse.Strip(false);

            var request = new PawnGenerationRequest(job.kind, null, PawnGenerationContext.NonPlayer, -1, forceGenerateNewPawn: true);
            Pawn monster = PawnGenerator.GeneratePawn(request);
            if (monster.Faction != null)
            {
                monster.SetFaction(null);
            }
            IntVec3 spot = cell.Walkable(map) ? cell : CellFinder.StandableCellNear(cell, map, 4f);
            GenSpawn.Spawn(monster, spot.IsValid ? spot : cell, map);
            monster.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, "N-4 mutation", forced: true, forceWake: true, transitionSilently: true);

            corpse.Destroy();

            Find.LetterStack.ReceiveLetter("Void_N4MutatedLabel".Translate(),
                "Void_N4MutatedText".Translate(name, job.kind.label), LetterDefOf.ThreatBig, new TargetInfo(monster));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref jobs, "jobs", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                jobs ??= new List<MutationJob>();
                jobs.RemoveAll(j => j == null);
            }
        }
    }
}
