using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    public class CompProperties_MutantDecay : CompProperties
    {
        /// <summary>How long the skeleton lies there after it has formed before it crumbles. Counted in rot time, so cold slows it.</summary>
        public int skeletonLingerTicks = 72000;

        public CompProperties_MutantDecay()
        {
            compClass = typeof(CompMutantDecay);
        }
    }

    /// <summary>
    /// What a monster's corpse does after death: it splashes, then seeps while it rots, then collapses into an
    /// oversized skeleton, which later crumbles to dust. The timings are the corpse's own rot timings (see the
    /// corpse def patch), so the state saves, loads and respects cold like any other rotting corpse.
    /// </summary>
    public class CompMutantDecay : ThingComp
    {
        private int lastStage = -1;
        private bool deathFxDone;

        private CompProperties_MutantDecay Props => (CompProperties_MutantDecay)props;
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
                    break;
                case RotStage.Dessicated:
                    if (rot.RotProgress > rot.PropsRot.TicksToDessicated + Props.skeletonLingerTicks)
                    {
                        Crumble(map);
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
            else if (rot.Stage == RotStage.Dessicated)
            {
                Collapse(map);
            }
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

        /// <summary>The flesh gives way all at once and leaves the skeleton lying in it.</summary>
        private void Collapse(Map map)
        {
            var loc = parent.DrawPos;
            MutantFx.Ichors(map, parent.Position, 3);
            for (int i = 0; i < 9; i++)
            {
                MutantFx.Puff(map, MutantFx.Around(loc, 1.4f), Rand.Range(1.2f, 2.2f), i % 3 == 0 ? MutantFx.BoneColor : MutantFx.IchorColor);
            }
            MutantFx.Sound("Hive_Spawn", parent.Position, map);
        }

        private void Crumble(Map map)
        {
            var loc = parent.DrawPos;
            for (int i = 0; i < 6; i++)
            {
                MutantFx.Puff(map, MutantFx.Around(loc, 1.2f), Rand.Range(1.0f, 1.8f), MutantFx.BoneColor);
            }
            if (!parent.Destroyed)
            {
                parent.Destroy();
            }
        }
    }

    /// <summary>Gives each monster the oversized vanilla skeleton from its settings, so the dessicated stage looks like something.</summary>
    [StaticConstructorOnStartup]
    public static class MutantSkeletons
    {
        static MutantSkeletons()
        {
            foreach (var kind in DefDatabase<PawnKindDef>.AllDefsListForReading)
            {
                var race = kind.race;
                if (race == null || !typeof(Mutant).IsAssignableFrom(race.thingClass))
                {
                    continue;
                }
                var visuals = race.GetModExtension<MutantVisuals>();
                if (visuals == null || kind.lifeStages == null)
                {
                    continue;
                }
                foreach (var stage in kind.lifeStages)
                {
                    if (stage == null || stage.dessicatedBodyGraphicData != null || stage.bodyGraphicData == null)
                    {
                        continue;
                    }
                    var size = stage.bodyGraphicData.drawSize * visuals.skeletonScale;
                    stage.dessicatedBodyGraphicData = new GraphicData
                    {
                        texPath = visuals.skeletonTexPath,
                        graphicClass = typeof(Graphic_Single),
                        drawSize = size,
                        shadowData = stage.bodyGraphicData.shadowData
                    };
                }
            }
        }
    }
}
