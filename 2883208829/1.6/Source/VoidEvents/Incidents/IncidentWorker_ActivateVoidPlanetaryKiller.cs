using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;
using UnityEngine;
using RimWorld.Planet;

namespace VoidEvents
{
    public class IncidentWorker_ActivateVoidPlanetaryKiller : IncidentWorker
    {
        public static int FindTileAtIceSheet()
        {
            var list = new List<PlanetTile>();
            for (int i = 0; i < Find.WorldGrid.TilesCount; i++)
            {
                if (Find.WorldGrid[i].PrimaryBiome == BiomeDefOf.IceSheet && IsValid(i))
                {
                    list.Add(i);
                }
            }
            if (list.TryRandomElement(out var tile))
            {
                return tile;
            }
            if (TileFinder.TryFindNewSiteTile(out tile, 30) && IsValid(tile))
            {
                return tile;
            }
            if (TileFinder.TryFindNewSiteTile(out tile) && IsValid(tile))
            {
                return tile;
            }
            list = new List<PlanetTile>();
            for (int i = 0; i < Find.WorldGrid.TilesCount; i++)
            {
                if (IsValid(i))
                {
                    list.Add(i);
                }
            }
            if (list.TryRandomElement(out tile))
            {
                return tile;
            }
            return -1;
        }

        public static bool IsPassable(int i)
        {
            return Find.WorldGrid[i].hilliness != Hilliness.Impassable && !Find.WorldGrid[i].PrimaryBiome.impassable;
        }

        public static bool IsValid(int i)
        {
            return IsPassable(i) && !Find.WorldObjects.ObjectsAt(i).Any();
        }

        public override bool TryExecuteWorker(IncidentParms parms)
        {
            var tile = FindTileAtIceSheet();
            if (tile < 0)
            {
                return false;
            }
            parms.faction = Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID);
            var worldObject = VoidUtils.MakeSite(VoidDefOf.Void_PlanetaryKillerSite, VoidDefOf2.Void_PlanetaryKillerSite, tile, parms.faction);
            Find.WorldObjects.Add(worldObject);
            var part = worldObject.parts.FirstOrDefault(x => x.def == VoidDefOf2.Void_PlanetaryKillerSite);
            part.parms.threatPoints = 2000;
            GameConditionManager gameConditionManager = Find.World.GameConditionManager;
            GameCondition gameCondition = GameConditionMaker.MakeCondition(duration: Mathf.RoundToInt(def.durationDays.RandomInRange * 60000f), def: def.gameCondition);
            gameConditionManager.RegisterCondition(gameCondition);
            parms.letterHyperlinkThingDefs = gameCondition.def.letterHyperlinks;
            SendStandardLetter(def.letterLabel, gameCondition.LetterText, def.letterDef, parms, worldObject);
            return true;
        }
    }
}