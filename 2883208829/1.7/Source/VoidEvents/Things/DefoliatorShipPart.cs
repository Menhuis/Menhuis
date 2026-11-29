using System.Collections.Generic;
using System.Text;
using Verse;
using RimWorld;
using UnityEngine;
using Verse.AI.Group;

namespace VoidEvents
{
    class DefoliatorShipPart : Building
    {
        public int tickToSpawnHostiles = 0;
        public bool spawnOnce = false;
        public ShipPawnTypes options;
        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            options = this.def.GetModExtension<ShipPawnTypes>();
            if (!respawningAfterLoad)
            {
                tickToSpawnHostiles = Find.TickManager.TicksAbs + new IntRange(4 * GenDate.TicksPerDay, 7 * GenDate.TicksPerDay).RandomInRange;
            }
        }

        public override void PostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            if (this.Map != null)
            {
                SpawnThreats();
            }
            base.PostApplyDamage(dinfo, totalDamageDealt);
        }

        public void SpawnThreats()
        {
            if (spawnOnce || options == null || Map == null)
            {
                return;
            }
            spawnOnce = true;

            var chosenPawnType = options.pawnSpawnOptions.RandomElement();
            var voidFaction = Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID);
            var faction = chosenPawnType.factionDef != null
                ? Find.FactionManager.FirstFactionOfDef(chosenPawnType.factionDef) ?? voidFaction
                : voidFaction;

            var pawns = new List<Pawn>();
            for (int i = 0; i < chosenPawnType.amount; i++)
            {
                var pawn = PawnGenerator.GeneratePawn(chosenPawnType.pawnKindDef, faction);
                // The part itself blocks its own cell, so spawn next to it.
                GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(Position, Map, 3), Map);
                pawns.Add(pawn);
            }
            if (pawns.Count > 0)
            {
                LordMaker.MakeNewLord(faction, new LordJob_AssaultColony(faction), Map, pawns);
            }
        }

        public override void Tick()
        {
            base.Tick();
            if (!spawnOnce && Find.TickManager.TicksAbs >= tickToSpawnHostiles)
            {
                SpawnThreats();
            }
        }

        public override string GetInspectString()
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.Append(base.GetInspectString() + "\n");
            Vector2 vector = Find.WorldGrid.LongLatOf(this.Map.Tile);
            stringBuilder.Append("Void.tickToSpawnHostiles".Translate() + GenDate.DateReadoutStringAt((long)this.tickToSpawnHostiles, vector));
            return stringBuilder.ToString().TrimEndNewlines();
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tickToSpawnHostiles, "tickToSpawnHostiles");
            Scribe_Values.Look(ref spawnOnce, "spawnOnce");
        }
    }
}