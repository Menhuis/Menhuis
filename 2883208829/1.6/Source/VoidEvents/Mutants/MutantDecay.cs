using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    public class CompProperties_MutantDecay : CompProperties
    {
        public CompProperties_MutantDecay()
        {
            compClass = typeof(CompMutantDecay);
        }
    }

    /// <summary>
    /// What a monster's corpse does after death: it splashes, then seeps while it rots (the game draws the monster itself
    /// in its rotten tint during that stage), and then dissolves away. There is no skeleton stage: the corpse is removed
    /// just before the game would switch it to the dessicated look. The timings are the corpse's own rot timings (see the
    /// corpse def patch, <c>rotStartDays</c> and <c>dessicatedDays</c> in the race's settings), so the state saves, loads
    /// and respects cold like any other rotting corpse.
    /// </summary>
    public class CompMutantDecay : ThingComp
    {
        /// <summary>
        /// The corpse dissolves this many rot ticks before it would become dessicated. It must be larger than the most
        /// rot a corpse can gain between two rare ticks (250), so the check can never skip over the window.
        /// </summary>
        private const int DissolveLeadTicks = 300;

        private int lastStage = -1;
        private bool deathFxDone;

        private Corpse Corpse => parent as Corpse;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            var rot = parent.GetComp<CompRottable>();
            if (rot != null && lastStage < 0)
            {
                lastStage = (int)rot.Stage;
            }
            if (!respawningAfterLoad && !deathFxDone && Corpse != null && Corpse.Age < 180)
            {
                deathFxDone = true;
                DeathSplash();
            }
        }

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            if (signal == "RotStageChanged")
            {
                CheckStage(parent.GetComp<CompRottable>());
            }
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            var map = parent.Map;
            if (map == null || !parent.Spawned)
            {
                return;
            }
            var rot = parent.GetComp<CompRottable>();
            if (rot == null)
            {
                return;
            }
            CheckStage(rot);

            // Dissolve before the dessicated stage is ever drawn. A corpse that is already dessicated (an old save)
            // goes the same way.
            if (rot.Stage == RotStage.Dessicated || rot.RotProgress >= rot.PropsRot.TicksToDessicated - DissolveLeadTicks)
            {
                Dissolve(map);
                return;
            }

            switch (rot.Stage)
            {
                case RotStage.Fresh:
                    if (Rand.Chance(0.5f))
                    {
                        MutantFx.Smoke(map, MutantFx.Around(parent.DrawPos, 0.6f), 0.7f);
                    }
                    break;
                case RotStage.Rotting:
                    Seep(map);
                    // The closer it gets to dissolving, the more of it drifts off.
                    float span = rot.PropsRot.TicksToDessicated - rot.PropsRot.TicksToRotStart;
                    if (span > 0f && (rot.RotProgress - rot.PropsRot.TicksToRotStart) / span > 0.7f)
                    {
                        Seep(map);
                    }
                    break;
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref lastStage, "lastStage", -1);
            Scribe_Values.Look(ref deathFxDone, "deathFxDone");
        }

        private void CheckStage(CompRottable rot)
        {
            if (rot == null)
            {
                return;
            }
            int stage = (int)rot.Stage;
            if (stage == lastStage)
            {
                return;
            }
            lastStage = stage;
            var map = parent.Map;
            if (map == null || !parent.Spawned)
            {
                return;
            }
            if (rot.Stage == RotStage.Rotting)
            {
                Bloat(map);
            }
            // Dessicated is handled in CompTickRare: the corpse is not destroyed from inside the rot comp's own signal.
        }

        private void DeathSplash()
        {
            var map = parent.Map;
            var loc = parent.DrawPos;
            MutantFx.Ichors(map, parent.Position, 2);
            for (int i = 0; i < 4; i++)
            {
                MutantFx.Puff(map, MutantFx.Around(loc, 0.8f), Rand.Range(0.8f, 1.4f), MutantFx.IchorColor);
            }
        }

        /// <summary>The body swells and splits: a wet burst, a pool of bile, a cloud of spores.</summary>
        private void Bloat(Map map)
        {
            var loc = parent.DrawPos;
            MutantFx.Biles(map, parent.Position, 2);
            MutantFx.Slimes(map, parent.Position, 2);
            for (int i = 0; i < 7; i++)
            {
                MutantFx.Puff(map, MutantFx.Around(loc, 1.1f), Rand.Range(1.0f, 1.9f), i % 2 == 0 ? MutantFx.SporeColor : MutantFx.IchorColor);
            }
            MutantFx.Sound("Hive_Spawn", parent.Position, map);
        }

        /// <summary>Slow seep while rotting: drifting spores, now and then a pool.</summary>
        private void Seep(Map map)
        {
            var loc = parent.DrawPos;
            MutantFx.Puff(map, MutantFx.Around(loc, 0.9f), Rand.Range(0.6f, 1.1f), MutantFx.SporeColor);
            if (Rand.Chance(0.35f))
            {
                MutantFx.Smoke(map, MutantFx.Around(loc, 0.7f), 0.8f);
            }
            if (Rand.Chance(0.12f))
            {
                MutantFx.Slimes(map, parent.Position, 1);
            }
        }

        /// <summary>The body breaks down into a cloud of spores and a stain, and is gone.</summary>
        private void Dissolve(Map map)
        {
            var loc = parent.DrawPos;
            MutantFx.Ichors(map, parent.Position, 1);
            for (int i = 0; i < 6; i++)
            {
                MutantFx.Puff(map, MutantFx.Around(loc, 1.2f), Rand.Range(1.0f, 1.8f), i % 2 == 0 ? MutantFx.SporeColor : MutantFx.IchorColor);
            }
            MutantFx.Smoke(map, MutantFx.Around(loc, 0.6f), 1.2f);
            if (!parent.Destroyed)
            {
                parent.Destroy();
            }
        }
    }

    /// <summary>
    /// The game draws nothing at all for a corpse in the dessicated stage when the creature has no dessicated graphic.
    /// Corpses dissolve before they get there, but this gives every monster the normal body as a fallback so that a
    /// corpse that does reach that stage (an old save, a debug action) still shows the monster instead of vanishing.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class MutantDessicatedFallback
    {
        static MutantDessicatedFallback()
        {
            foreach (var kind in DefDatabase<PawnKindDef>.AllDefsListForReading)
            {
                var race = kind.race;
                if (race == null || !typeof(Mutant).IsAssignableFrom(race.thingClass) || kind.lifeStages == null)
                {
                    continue;
                }
                foreach (var stage in kind.lifeStages)
                {
                    if (stage == null || stage.dessicatedBodyGraphicData != null || stage.bodyGraphicData == null)
                    {
                        continue;
                    }
                    stage.dessicatedBodyGraphicData = Copy(stage.bodyGraphicData);
                }
            }
        }

        private static GraphicData Copy(GraphicData source)
        {
            var copy = new GraphicData();
            foreach (var field in typeof(GraphicData).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                field.SetValue(copy, field.GetValue(source));
            }
            return copy;
        }
    }
}
