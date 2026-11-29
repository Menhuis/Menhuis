using RimWorld;
using RimWorld.Planet;

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RH_Resurrector
{
    public class PawnToResurrect : IExposable
    {
        public int tickToResurrect;
        public Pawn pawnToResurrect;
        public int tile;

        // Animation state, not saved: a reload just starts the last few seconds again.
        public float baseAngle = float.NaN;

        public PawnToResurrect()
        {

        }
        public PawnToResurrect(Pawn pawn, int tickToResurrect, int tile)
        {
            this.pawnToResurrect = pawn;
            this.tickToResurrect = tickToResurrect;
            this.tile = tile;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref tickToResurrect, "tickToResurrect");
            Scribe_Values.Look(ref tile, "tile");
            Scribe_References.Look(ref pawnToResurrect, "pawnToResurrect", saveDestroyedThings: true);
        }
    }

    public class HediffCompProperties_Resurrection : HediffCompProperties
    {
        public int ticksToResurrect;
        /// <summary>How long before the resurrection the body starts to stir.</summary>
        public int riseTicks = 240;

        public HediffCompProperties_Resurrection()
        {
            this.compClass = typeof(HediffComp_Resurrection);
        }
    }

    public class HediffComp_Resurrection : HediffComp
    {
        public HediffCompProperties_Resurrection Props => base.props as HediffCompProperties_Resurrection;

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            Register();
        }

        public override void Notify_PawnKilled()
        {
            base.Notify_PawnKilled();
            Register();
        }

        // Both notifications can fire for the same death, so only the first one counts.
        private void Register()
        {
            var pawn = Pawn;
            var comp = Current.Game.GetComponent<GameComponent_PawnResurrector>();
            if (comp.pawnsToResurrect.Any(x => x.pawnToResurrect == pawn))
            {
                return;
            }
            comp.pawnsToResurrect.Add(new PawnToResurrect(pawn, Find.TickManager.TicksAbs + Props.ticksToResurrect, pawn.Tile));
        }
    }

    public class GameComponent_PawnResurrector : GameComponent
    {
        public List<PawnToResurrect> pawnsToResurrect = new List<PawnToResurrect>();
        public GameComponent_PawnResurrector()
        {
        }
        public GameComponent_PawnResurrector(Game game)
        {
        }

        private static readonly List<Hediff> tmpHediffsToTend = new List<Hediff>();

        public override void GameComponentTick()
        {
            if (pawnsToResurrect.Count == 0)
            {
                return;
            }
            int now = Find.TickManager.TicksAbs;
            for (int i = pawnsToResurrect.Count - 1; i >= 0; i--)
            {
                var data = pawnsToResurrect[i];
                var pawn = data.pawnToResurrect;
                // Nothing left to resurrect: pawn is gone, or is already alive again (revived some other way).
                if (pawn == null || !pawn.Dead && !pawn.Destroyed || pawn.Destroyed && pawn.Corpse == null)
                {
                    pawnsToResurrect.RemoveAt(i);
                    continue;
                }
                // Nothing to bring back once the brain has been destroyed or taken (a skull that was cut out stays dead).
                if (pawn.health?.hediffSet != null && pawn.health.hediffSet.GetBrain() == null)
                {
                    pawnsToResurrect.RemoveAt(i);
                    continue;
                }
                if (now < data.tickToResurrect || pawn.Corpse == null)
                {
                    if (pawn.Corpse != null)
                    {
                        Stir(data, pawn.Corpse, data.tickToResurrect - now);
                    }
                    continue;
                }
                try
                {
                    Resurrect(data);
                }
                catch (System.Exception ex)
                {
                    Log.Error($"[RH_Resurrector] Failed to resurrect {pawn.LabelShortCap}: {ex}");
                }
                pawnsToResurrect.RemoveAt(i); // done, or failed: never retry every tick
            }
        }

        private static void Resurrect(PawnToResurrect data)
        {
            var pawn = data.pawnToResurrect;
            var corpse = pawn.Corpse;
            if (corpse.ParentHolder is Building_Grave grave)
            {
                grave.Open();
            }
            else if (corpse.holdingOwner != null && !corpse.Spawned)
            {
                var map = corpse.MapHeld;
                if (map != null)
                {
                    var pos = corpse.PositionHeld;
                    corpse.holdingOwner.Remove(corpse);
                    GenSpawn.Spawn(corpse, pos, map);
                }
            }

            Map burstMap = corpse.Map;
            IntVec3 burstCell = corpse.Position;
            Vector3 burstAt = corpse.DrawPos;
            bool wasSpawned = corpse.Spawned;
            RestoreAngle(data, corpse);

            ResurrectionUtility.TryResurrect(pawn);
            RemoveResurrectionSideEffects(pawn);

            if (wasSpawned && pawn.Spawned)
            {
                Rise(pawn, burstMap, burstCell, burstAt);
            }

            if (pawn.Spawned && pawn.equipment.Primary == null && pawn.kindDef.defName == "RH_VOID_Undying")
            {
                GiveBackWeapon(pawn);
            }

            PortraitsCache.SetDirty(pawn);
            if (pawn.IsWorldPawn() && pawn.Faction == Faction.OfPlayer)
            {
                var neighbors = new List<PlanetTile>();
                Find.WorldGrid.GetTileNeighbors(data.tile, neighbors);
                int dest = neighbors.RandomElement();
                CaravanFormingUtility.FormAndCreateCaravan(new List<Pawn> { pawn }, Faction.OfPlayer, data.tile, dest, dest);
                Find.LetterStack.ReceiveLetter("Void_ResurrectionLabel".Translate(pawn.Named("PAWN")),
                    "Void_ResurrectionDesc".Translate(pawn.Named("PAWN")), LetterDefOf.PositiveEvent, pawn);
            }
        }

        private static readonly Color BloodColor = new Color(0.45f, 0.04f, 0.04f, 0.9f);
        private static readonly Color FleshColor = new Color(0.55f, 0.18f, 0.14f, 0.8f);

        private static Vector3 Around(Vector3 centre, float radius)
        {
            Vector2 r = Rand.InsideUnitCircle * radius;
            return new Vector3(centre.x + r.x, centre.y, centre.z + r.y);
        }

        private static void Puff(Map map, Vector3 loc, float scale, Color color)
        {
            if (map != null && loc.ShouldSpawnMotesAt(map))
            {
                FleckMaker.ThrowDustPuffThick(loc, map, scale, color);
            }
        }

        /// <summary>The last seconds before a resurrection: the body shudders, bleeds and starts to swell.</summary>
        private static void Stir(PawnToResurrect data, Corpse corpse, int ticksLeft)
        {
            const int Window = 240;
            if (!corpse.Spawned || ticksLeft > Window)
            {
                return;
            }
            var map = corpse.Map;
            var loc = corpse.DrawPos;
            float p = 1f - Mathf.Clamp01(ticksLeft / (float)Window);

            try
            {
                var wiggler = corpse.InnerPawn.Drawer.renderer.wiggler;
                if (float.IsNaN(data.baseAngle))
                {
                    data.baseAngle = wiggler.downedAngle;
                }
                wiggler.SetToCustomRotation(data.baseAngle + Rand.Range(-1f, 1f) * Mathf.Lerp(1f, 12f, p * p));
            }
            catch (System.Exception)
            {
                // cosmetic only
            }

            if (ticksLeft % 12 == 0)
            {
                Puff(map, Around(loc, 0.6f), Rand.Range(0.4f, 0.8f), p > 0.5f ? BloodColor : FleshColor);
            }
            if (p > 0.3f && ticksLeft % 40 == 0)
            {
                FilthMaker.TryMakeFilth(corpse.Position, map, ThingDefOf.Filth_Blood, 1);
            }
            if (p > 0.7f && ticksLeft % 8 == 0)
            {
                FleckMaker.ThrowSmoke(Around(loc, 0.5f), map, 0.8f);
            }
        }

        private static void RestoreAngle(PawnToResurrect data, Corpse corpse)
        {
            if (float.IsNaN(data.baseAngle))
            {
                return;
            }
            try
            {
                corpse.InnerPawn.Drawer.renderer.wiggler.SetToCustomRotation(data.baseAngle);
            }
            catch (System.Exception)
            {
                // cosmetic only
            }
        }

        /// <summary>The body bursts its way back to life: a wet spray, a pool, a moment of dazed shaking, and a notice.</summary>
        private static void Rise(Pawn pawn, Map map, IntVec3 cell, Vector3 at)
        {
            for (int i = 0; i < 10; i++)
            {
                Puff(map, Around(at, 1.4f), Rand.Range(0.9f, 1.8f), i % 2 == 0 ? BloodColor : FleshColor);
            }
            FilthMaker.TryMakeFilth(cell, map, ThingDefOf.Filth_Blood, 3);
            DefDatabase<SoundDef>.GetNamedSilentFail("Hive_Spawn")?.PlayOneShot(new TargetInfo(cell, map));
            pawn.stances?.stunner?.StunFor(90, null, false, false);

            bool ours = pawn.Faction == Faction.OfPlayer;
            if (ours || map == Find.CurrentMap || map.IsPlayerHome)
            {
                string text = ours
                    ? "Void_UndyingResurrectedColonist".Translate(pawn.Named("PAWN")).Resolve()
                    : "Void_UndyingResurrected".Translate().Resolve();
                Messages.Message(text, pawn, ours ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NegativeEvent);
            }
        }

        /// <summary>Clears the injuries, sicknesses and consciousness penalties that come with being revived.</summary>
        private static void RemoveResurrectionSideEffects(Pawn pawn)
        {
            var hediffs = pawn.health.hediffSet.hediffs;
            tmpHediffsToTend.Clear();
            for (int i = 0; i < hediffs.Count; i++)
            {
                var hediff = hediffs[i];
                try
                {
                    if (hediff.TendableNow() || hediff is Hediff_Addiction || hediff is Hediff_Injury
                        || (hediff is HediffWithComps withComps && withComps.TryGetComp<HediffComp_Immunizable>() != null)
                        || hediff.def.makesSickThought
                        || hediff is not Hediff_Implant && hediff.CapMods.Any(x => x?.capacity == PawnCapacityDefOf.Consciousness && (x.offset < 0 || x.setMax < 1)))
                    {
                        tmpHediffsToTend.Add(hediff);
                    }
                }
                catch
                {
                    // A hediff from another mod that throws here is simply left alone.
                }
            }
            // Each hediff once. (The old nested loop removed every hediff once per hediff in the list.)
            for (int i = 0; i < tmpHediffsToTend.Count; i++)
            {
                pawn.health.RemoveHediff(tmpHediffsToTend[i]);
            }
            tmpHediffsToTend.Clear();
        }

        private static void GiveBackWeapon(Pawn pawn)
        {
            var firstWeapon = pawn.inventory.GetDirectlyHeldThings().OfType<ThingWithComps>().FirstOrDefault(x => x.def.IsWeapon);
            if (firstWeapon != null)
            {
                firstWeapon.holdingOwner?.Remove(firstWeapon);
                pawn.equipment.MakeRoomFor(firstWeapon);
                pawn.equipment.AddEquipment(firstWeapon);
                return;
            }
            var job = new JobGiver_PickUpOpportunisticWeapon().TryGiveJob(pawn);
            if (job != null)
            {
                pawn.jobs.TryTakeOrderedJob(job);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look<PawnToResurrect>(ref pawnsToResurrect, "pawnsToBeResurrected", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                pawnsToResurrect ??= new List<PawnToResurrect>();
            }
        }
    }
}
