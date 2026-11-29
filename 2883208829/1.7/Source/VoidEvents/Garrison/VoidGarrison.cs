using System.Collections.Generic;
using RimWorld;
using RimWorld.BaseGen;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace VoidEvents
{
    /// <summary>
    /// Makes sure a freshly generated V.O.I.D. base really contains its garrison.
    ///
    /// BaseGen creates the garrison last, after the walls, sandbags and turrets are in place, and silently throws a
    /// pawn away when it finds no free reachable cell for it. Encounter Framework then stamps the saved base layout
    /// on top, which can bury pawns inside buildings. Both leave bases empty. This class
    ///  1. places pawns BaseGen could not place on the nearest free cell, or holds them back until the base is done,
    ///  2. frees pawns that ended up inside a building,
    ///  3. tops the garrison up when it is still too small.
    /// </summary>
    public static class VoidGarrison
    {
        /// <summary>A garrison smaller than this many able fighters (at the default garrison size) is topped up.</summary>
        private const int BaseMinimumFighters = 10;
        /// <summary>Roughly what one garrison pawn is worth in raid points, used to size a top-up.</summary>
        private const float PointsPerPawn = 110f;
        private const float MaxTopUpPoints = 4000f;
        private const int TopUpSlack = 3;
        private const int SearchRadius = 30;

        private class PendingPawn
        {
            public Pawn pawn;
            public Lord lord;
            public IntVec3 centre;
        }

        // Maps whose V.O.I.D. garrison is being generated right now.
        private static readonly HashSet<Map> generating = new HashSet<Map>();
        private static readonly Dictionary<Map, List<PendingPawn>> pending = new Dictionary<Map, List<PendingPawn>>();

        public static bool IsVoidFaction(Faction faction) => faction != null && faction.def == VoidDefOf.RH_VOID;

        private static int MinimumFighters => Mathf.Max(4, Mathf.RoundToInt(BaseMinimumFighters * VoidSettings.GarrisonSize));

        /// <summary>Forget everything (new game / game loaded): these maps and pawns belong to the previous session.</summary>
        public static void Reset()
        {
            generating.Clear();
            pending.Clear();
        }

        /// <summary>Called by the V.O.I.D. settlement resolver so we know this map's generation is ours to finish.</summary>
        public static void BeginMap(Map map)
        {
            if (VoidSettings.EnsureBaseGarrison)
            {
                generating.Add(map);
            }
        }

        /// <summary>BaseGen found no cell for a garrison pawn that has already been generated. Do not lose it.</summary>
        public static void HandleUnplaced(ResolveParams rp)
        {
            Map map = BaseGen.globalSettings.map;
            Pawn pawn = rp.singlePawnToSpawn;
            generating.Add(map);

            if (TryFindFreeCell(map, rp.rect.CenterCell, rp.rect, out IntVec3 cell))
            {
                Place(pawn, cell, map, rp.singlePawnLord);
                return;
            }

            // Nowhere to stand yet; the base is probably still being built. Try again once it is finished.
            if (!pending.TryGetValue(map, out var list))
            {
                pending[map] = list = new List<PendingPawn>();
            }
            if (!list.Exists(p => p.pawn == pawn))
            {
                list.Add(new PendingPawn { pawn = pawn, lord = rp.singlePawnLord, centre = rp.rect.CenterCell });
            }
        }

        /// <summary>Runs after the map and the Encounter Framework layout have been generated.</summary>
        public static void FinishMap(Map map)
        {
            if (!generating.Remove(map))
            {
                return;
            }
            // Only ever touch a map in the tick it was created; never re-garrison a base the player has played in.
            bool fresh = Find.TickManager.TicksGame - map.generationTick <= 1;
            Faction faction = map.ParentFaction;
            if (!fresh || !IsVoidFaction(faction))
            {
                DiscardPending(map);
                return;
            }

            FlushPending(map);
            FreeBuriedPawns(map, faction);
            TopUpGarrison(map, faction);
        }

        private static void FlushPending(Map map)
        {
            if (!pending.TryGetValue(map, out var list))
            {
                return;
            }
            pending.Remove(map);
            foreach (var entry in list)
            {
                if (entry.pawn.Destroyed || entry.pawn.Spawned)
                {
                    continue;
                }
                CellRect around = CellRect.CenteredOn(entry.centre, 10);
                if (TryFindFreeCell(map, entry.centre, around, out IntVec3 cell))
                {
                    Place(entry.pawn, cell, map, entry.lord);
                }
                else
                {
                    Find.WorldPawns.PassToWorld(entry.pawn, PawnDiscardDecideMode.Discard);
                }
            }
        }

        private static void DiscardPending(Map map)
        {
            if (!pending.TryGetValue(map, out var list))
            {
                return;
            }
            pending.Remove(map);
            foreach (var entry in list)
            {
                if (!entry.pawn.Destroyed && !entry.pawn.Spawned)
                {
                    Find.WorldPawns.PassToWorld(entry.pawn, PawnDiscardDecideMode.Discard);
                }
            }
        }

        /// <summary>Moves faction pawns that are standing inside a wall, turret or other solid building to a free cell.</summary>
        private static void FreeBuriedPawns(Map map, Faction faction)
        {
            var pawns = map.mapPawns.SpawnedPawnsInFaction(faction);
            for (int i = pawns.Count - 1; i >= 0; i--)
            {
                Pawn pawn = pawns[i];
                if (pawn.Position.Standable(map))
                {
                    continue;
                }
                if (TryFindFreeCell(map, pawn.Position, CellRect.CenteredOn(pawn.Position, 6), out IntVec3 cell))
                {
                    pawn.Position = cell;
                    pawn.Notify_Teleported(false, true);
                }
            }
        }

        private static void TopUpGarrison(Map map, Faction faction)
        {
            int fighters = 0;
            var present = map.mapPawns.SpawnedPawnsInFaction(faction);
            for (int i = 0; i < present.Count; i++)
            {
                if (!present[i].Downed && present[i].kindDef.isFighter)
                {
                    fighters++;
                }
            }
            int missing = MinimumFighters - fighters;
            if (missing <= 0)
            {
                return;
            }

            // Size the top-up to the gap. The garrison now includes cheap rank-and-file soldiers, so a fixed large
            // budget would buy far more pawns than the base needs.
            var parms = new PawnGroupMakerParms
            {
                groupKind = PawnGroupKindDefOf.Settlement,
                tile = map.Tile,
                faction = faction,
                points = Mathf.Clamp(missing * PointsPerPawn, 600f, MaxTopUpPoints),
                inhabitants = true,
                generateFightersOnly = true,
            };
            IntVec3 centre = map.Center;
            var newcomers = new List<Pawn>(PawnGroupMakerUtility.GeneratePawns(parms));
            if (newcomers.Count == 0)
            {
                return;
            }
            while (newcomers.Count > missing + TopUpSlack)
            {
                Pawn extra = newcomers[newcomers.Count - 1];
                newcomers.RemoveAt(newcomers.Count - 1);
                Find.WorldPawns.PassToWorld(extra, PawnDiscardDecideMode.Discard);
            }

            Lord lord = LordMaker.MakeNewLord(faction, new LordJob_DefendBase(faction, centre, 0, false), map);
            CellRect around = CellRect.CenteredOn(centre, 10);
            foreach (Pawn pawn in newcomers)
            {
                if (TryFindFreeCell(map, centre, around, out IntVec3 cell))
                {
                    Place(pawn, cell, map, lord);
                }
                else
                {
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
                }
            }
            Log.Message($"[V.O.I.D.] Base {map.Parent?.LabelCap} had only {fighters} fighters after generation; added {newcomers.Count} garrison pawns.");
        }

        private static void Place(Pawn pawn, IntVec3 cell, Map map, Lord lord)
        {
            GenSpawn.Spawn(pawn, cell, map);
            lord?.AddPawn(pawn);
        }

        /// <summary>A free, standable cell inside the rectangle, or failing that anywhere near its centre.</summary>
        private static bool TryFindFreeCell(Map map, IntVec3 centre, CellRect rect, out IntVec3 cell)
        {
            bool IsFree(IntVec3 c) => c.InBounds(map) && c.Standable(map) && c.GetFirstPawn(map) == null && c.GetEdifice(map) == null;

            if (CellFinder.TryFindRandomCellInsideWith(rect, IsFree, out cell))
            {
                return true;
            }
            return CellFinder.TryFindRandomCellNear(centre, map, SearchRadius, IsFree, out cell);
        }
    }
}
