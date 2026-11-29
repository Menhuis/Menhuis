using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Procedurally builds a single fortified Guild Hall on a faction map so the
    /// settlement reads as one large guild headquarters instead of a scattered
    /// village.
    ///
    /// Pure vanilla — no DLC or framework dependencies. Defs are looked up
    /// silent-fail; if a def is missing on a given install we skip that piece
    /// rather than crash map gen. Royalty/Ideology defs (Throne, Brazier,
    /// SculptureGrand) are used opportunistically when present and gracefully
    /// fall back to vanilla equivalents.
    ///
    /// Footprint — south-facing T-shape (entrance points south):
    ///
    ///     +---------------+--------+---------------+
    ///     |   BARRACKS    | STATUE |    ARMORY     |
    ///     |  (beds+table) | ALCOVE | (racks+forge) |
    ///     |   west wing   |        |   east wing   |
    ///     +---------------+        +---------------+
    ///                     |        |
    ///                     | GREAT  |   <- pillars every 6 cells
    ///                     |  HALL  |      down each side wall
    ///                     |        |
    ///                     |  BANQ  |   <- long banquet aisle
    ///                     |  AISLE |      (table+chairs)
    ///                     |        |
    ///                     +--D  D--+   <- main double doors
    ///                  [B]        [B]  <- corner braziers
    ///                     [flagstone]  <- plaza
    ///                  [B]        [B]
    /// </summary>
    internal static class GuildHallBuilder
    {
        // Footprint dimensions.
        private const int GreatHallWidth = 15;
        private const int GreatHallHeight = 36;
        private const int WingWidth = 15;   // shares one column with great hall
        private const int WingHeight = 12;
        private const int PlazaWidth = 11;
        private const int PlazaHeight = 4;
        private const int PillarSpacing = 6;

        // Defs resolved once.
        private static bool _defsResolved;
        private static ThingDef _wallDef;
        private static ThingDef _doorDef;
        private static ThingDef _wallStuff;
        private static ThingDef _doorStuff;
        private static ThingDef _bedDef;
        private static ThingDef _bedStuff;
        private static ThingDef _tableDef;
        private static ThingDef _headTableDef;
        private static ThingDef _chairDef;
        private static ThingDef _standingLampDef;
        private static ThingDef _torchLampDef;
        private static ThingDef _brazierDef;
        private static ThingDef _sculptureDef;
        private static ThingDef _throneDef;
        private static ThingDef _endTableDef;
        private static ThingDef _shelfDef;
        private static ThingDef _weaponRackDef;
        private static ThingDef _smithingDef;
        private static TerrainDef _interiorFloor;
        private static TerrainDef _hallFloor;
        private static TerrainDef _plazaFloor;
        private static TerrainDef _carpetFloor;

        public static void Build(Map map, Faction faction)
        {
            if (map == null || faction == null) return;
            ResolveDefs();
            if (_wallDef == null) return; // catastrophic — bail

            ComputeRects(map, out CellRect greatHall, out CellRect westWing, out CellRect eastWing);
            CellRect[] rects = { greatHall, westWing, eastWing };

            foreach (var r in rects) ClearArea(map, r);

            // Each rect gets its own perimeter — shared columns become 1-cell-thick
            // internal walls separating wings from the great hall, which we then
            // punch doors through.
            foreach (var r in rects) BuildPerimeter(map, r, faction);

            PaintInterior(map, greatHall, _hallFloor);
            PaintInterior(map, westWing, _interiorFloor);
            PaintInterior(map, eastWing, _interiorFloor);

            foreach (var r in rects) RoofRect(map, r);

            PlaceDoors(map, greatHall, westWing, eastWing, faction);
            PlaceGreatHallPillars(map, greatHall, faction);

            FurnishGreatHall(map, greatHall, faction);
            FurnishBarracks(map, westWing, faction);
            FurnishArmory(map, eastWing, faction);

            BuildPlaza(map, greatHall, faction);
        }

        // ----- def resolution -------------------------------------------------

        private static void ResolveDefs()
        {
            if (_defsResolved) return;
            _defsResolved = true;

            _wallDef         = ThingDefOf.Wall;
            _doorDef         = DefDatabase<ThingDef>.GetNamedSilentFail("Door");
            _bedDef          = DefDatabase<ThingDef>.GetNamedSilentFail("Bed");
            _tableDef        = DefDatabase<ThingDef>.GetNamedSilentFail("Table2x2c")
                               ?? DefDatabase<ThingDef>.GetNamedSilentFail("Table1x2c");
            _headTableDef    = DefDatabase<ThingDef>.GetNamedSilentFail("Table1x2c")
                               ?? _tableDef;
            _chairDef        = DefDatabase<ThingDef>.GetNamedSilentFail("DiningChair");
            _standingLampDef = DefDatabase<ThingDef>.GetNamedSilentFail("StandingLamp");
            _torchLampDef    = DefDatabase<ThingDef>.GetNamedSilentFail("TorchLamp");
            _brazierDef      = DefDatabase<ThingDef>.GetNamedSilentFail("Brazier")
                               ?? DefDatabase<ThingDef>.GetNamedSilentFail("Campfire")
                               ?? _torchLampDef;
            _sculptureDef    = DefDatabase<ThingDef>.GetNamedSilentFail("SculptureGrand")
                               ?? DefDatabase<ThingDef>.GetNamedSilentFail("SculptureLarge")
                               ?? DefDatabase<ThingDef>.GetNamedSilentFail("SculptureSmall");
            _throneDef       = DefDatabase<ThingDef>.GetNamedSilentFail("Throne")
                               ?? _chairDef;
            _endTableDef     = DefDatabase<ThingDef>.GetNamedSilentFail("EndTable");
            _shelfDef        = DefDatabase<ThingDef>.GetNamedSilentFail("Shelf");
            _weaponRackDef   = DefDatabase<ThingDef>.GetNamedSilentFail("WeaponRack")   // Royalty
                               ?? _shelfDef;
            _smithingDef     = DefDatabase<ThingDef>.GetNamedSilentFail("FueledSmithingBench")
                               ?? DefDatabase<ThingDef>.GetNamedSilentFail("ElectricSmithingBench");

            _wallStuff       = DefDatabase<ThingDef>.GetNamedSilentFail("BlocksGranite")
                               ?? DefDatabase<ThingDef>.GetNamedSilentFail("BlocksLimestone")
                               ?? DefDatabase<ThingDef>.GetNamedSilentFail("BlocksSandstone");
            _doorStuff       = DefDatabase<ThingDef>.GetNamedSilentFail("WoodLog")
                               ?? _wallStuff;
            _bedStuff        = _doorStuff;

            _interiorFloor   = DefDatabase<TerrainDef>.GetNamedSilentFail("PavedTile")
                               ?? TerrainDefOf.Concrete;
            _hallFloor       = DefDatabase<TerrainDef>.GetNamedSilentFail("FlagstoneGranite")
                               ?? DefDatabase<TerrainDef>.GetNamedSilentFail("StoneTileRough")
                               ?? _interiorFloor;
            _plazaFloor      = DefDatabase<TerrainDef>.GetNamedSilentFail("FlagstoneGranite")
                               ?? DefDatabase<TerrainDef>.GetNamedSilentFail("PavedTile")
                               ?? _interiorFloor;
            _carpetFloor     = DefDatabase<TerrainDef>.GetNamedSilentFail("CarpetTan")
                               ?? DefDatabase<TerrainDef>.GetNamedSilentFail("CarpetRed")
                               ?? DefDatabase<TerrainDef>.GetNamedSilentFail("FlagstoneSlate")
                               ?? _hallFloor;
        }

        // ----- geometry -------------------------------------------------------

        private static void ComputeRects(Map map, out CellRect greatHall, out CellRect westWing, out CellRect eastWing)
        {
            IntVec3 c = map.Center;

            int hallW = Math.Min(GreatHallWidth, map.Size.x - 12);
            int hallH = Math.Min(GreatHallHeight, map.Size.z - 12);
            int wingW = Math.Min(WingWidth, (map.Size.x - hallW - 8) / 2 + 1);
            int wingH = Math.Min(WingHeight, hallH / 3);

            greatHall = new CellRect(c.x - hallW / 2, c.z - hallH / 2, hallW, hallH).ClipInsideMap(map);
            // Wings sit at the top of the great hall, sharing one column with it.
            int wingTopZ = greatHall.maxZ;
            int wingMinZ = wingTopZ - wingH + 1;
            westWing = new CellRect(greatHall.minX - wingW + 1, wingMinZ, wingW, wingH).ClipInsideMap(map);
            eastWing = new CellRect(greatHall.maxX,             wingMinZ, wingW, wingH).ClipInsideMap(map);
        }

        private static void ClearArea(Map map, CellRect rect)
        {
            foreach (IntVec3 cell in rect)
            {
                if (!cell.InBounds(map)) continue;
                var things = new List<Thing>(map.thingGrid.ThingsListAtFast(cell));
                for (int i = 0; i < things.Count; i++)
                {
                    var t = things[i];
                    if (t == null || t.Destroyed) continue;
                    if (t is Pawn) continue;
                    try { t.Destroy(DestroyMode.Vanish); }
                    catch { /* swallow — single bad cell shouldn't kill gen */ }
                }
                map.snowGrid?.SetDepth(cell, 0f);
            }
        }

        // ----- shell ----------------------------------------------------------

        private static void BuildPerimeter(Map map, CellRect rect, Faction faction)
        {
            for (int x = rect.minX; x <= rect.maxX; x++)
            {
                TryPlaceWall(map, new IntVec3(x, 0, rect.minZ), faction);
                TryPlaceWall(map, new IntVec3(x, 0, rect.maxZ), faction);
            }
            for (int z = rect.minZ; z <= rect.maxZ; z++)
            {
                TryPlaceWall(map, new IntVec3(rect.minX, 0, z), faction);
                TryPlaceWall(map, new IntVec3(rect.maxX, 0, z), faction);
            }
        }

        private static void PaintInterior(Map map, CellRect rect, TerrainDef floor)
        {
            if (floor == null) return;
            var grid = map.terrainGrid;
            for (int x = rect.minX + 1; x <= rect.maxX - 1; x++)
            for (int z = rect.minZ + 1; z <= rect.maxZ - 1; z++)
            {
                var c = new IntVec3(x, 0, z);
                if (!c.InBounds(map)) continue;
                grid.SetTerrain(c, floor);
            }
        }

        private static void RoofRect(Map map, CellRect rect)
        {
            var roof = map.roofGrid;
            for (int x = rect.minX; x <= rect.maxX; x++)
            for (int z = rect.minZ; z <= rect.maxZ; z++)
            {
                var c = new IntVec3(x, 0, z);
                if (!c.InBounds(map)) continue;
                roof.SetRoof(c, RoofDefOf.RoofConstructed);
            }
        }

        // ----- doors ----------------------------------------------------------

        private static void PlaceDoors(Map map, CellRect greatHall, CellRect westWing, CellRect eastWing, Faction faction)
        {
            // Main entrance: south wall of great hall, two doors centered.
            int southZ = greatHall.minZ;
            int centerX = greatHall.minX + greatHall.Width / 2;
            ReplaceWithDoor(map, new IntVec3(centerX - 1, 0, southZ), faction);
            ReplaceWithDoor(map, new IntVec3(centerX,     0, southZ), faction);

            // West wing -> great hall: punch through the shared column.
            int westDoorZ = westWing.minZ + westWing.Height / 2;
            ReplaceWithDoor(map, new IntVec3(greatHall.minX, 0, westDoorZ), faction);

            // East wing -> great hall.
            int eastDoorZ = eastWing.minZ + eastWing.Height / 2;
            ReplaceWithDoor(map, new IntVec3(greatHall.maxX, 0, eastDoorZ), faction);
        }

        // ----- architectural detail -------------------------------------------

        private static void PlaceGreatHallPillars(Map map, CellRect greatHall, Faction faction)
        {
            // Single-cell wall extrusions on the inside of each long wall, every
            // PillarSpacing cells. Skip the wing-overlap range (top) and the
            // entrance area (bottom).
            int top = greatHall.maxZ - WingHeight - 1;
            int bottom = greatHall.minZ + 3;
            if (top - bottom < PillarSpacing) return;

            for (int z = bottom + 2; z <= top; z += PillarSpacing)
            {
                TryPlaceWall(map, new IntVec3(greatHall.minX + 1, 0, z), faction);
                TryPlaceWall(map, new IntVec3(greatHall.maxX - 1, 0, z), faction);
            }
        }

        // ----- furniture ------------------------------------------------------

        private static void FurnishGreatHall(Map map, CellRect greatHall, Faction faction)
        {
            int centerX = greatHall.minX + greatHall.Width / 2;

            // --- Throne alcove (north end) ---
            int alcoveZ = greatHall.maxZ - 2;

            // Carpet under the throne platform.
            if (_carpetFloor != null)
            {
                for (int dz = 0; dz <= 3; dz++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    var cell = new IntVec3(centerX + dx, 0, alcoveZ - dz);
                    if (cell.InBounds(map)) map.terrainGrid.SetTerrain(cell, _carpetFloor);
                }
            }

            // Grand sculpture as the focal piece.
            if (_sculptureDef != null)
                TryPlaceFurniture(map, _sculptureDef, _wallStuff, new IntVec3(centerX, 0, alcoveZ), Rot4.South, faction);

            // Braziers flanking the sculpture — tighter, feels ceremonial.
            TryPlaceFurniture(map, _brazierDef, _wallStuff, new IntVec3(centerX - 2, 0, alcoveZ),     Rot4.North, faction);
            TryPlaceFurniture(map, _brazierDef, _wallStuff, new IntVec3(centerX + 2, 0, alcoveZ),     Rot4.North, faction);

            // Guildmaster throne facing south.
            int throneZ = alcoveZ - 2;
            TryPlaceFurniture(map, _throneDef, _wallStuff, new IntVec3(centerX, 0, throneZ), Rot4.South, faction);

            // Head table directly in front of the throne (honorifics side-chairs).
            if (_headTableDef != null)
            {
                TryPlaceFurniture(map, _headTableDef, _wallStuff, new IntVec3(centerX - 1, 0, throneZ - 2), Rot4.North, faction);
                if (_chairDef != null)
                {
                    TryPlaceFurniture(map, _chairDef, _wallStuff, new IntVec3(centerX - 2, 0, throneZ - 2), Rot4.East,  faction);
                    TryPlaceFurniture(map, _chairDef, _wallStuff, new IntVec3(centerX + 1, 0, throneZ - 2), Rot4.West,  faction);
                }
            }

            // --- Banquet aisle (lower hall) ---
            if (_tableDef != null && _chairDef != null)
            {
                int aisleTop    = greatHall.maxZ - WingHeight - 2;
                int aisleBottom = greatHall.minZ + 3;
                for (int z = aisleBottom; z + 1 <= aisleTop; z += 3)
                {
                    TryPlaceFurniture(map, _tableDef, _wallStuff, new IntVec3(centerX - 1, 0, z), Rot4.North, faction);
                    // Two chairs per side so long tables feel populated.
                    TryPlaceFurniture(map, _chairDef, _wallStuff, new IntVec3(centerX - 2, 0, z),     Rot4.East, faction);
                    TryPlaceFurniture(map, _chairDef, _wallStuff, new IntVec3(centerX - 2, 0, z + 1), Rot4.East, faction);
                    TryPlaceFurniture(map, _chairDef, _wallStuff, new IntVec3(centerX + 1, 0, z),     Rot4.West, faction);
                    TryPlaceFurniture(map, _chairDef, _wallStuff, new IntVec3(centerX + 1, 0, z + 1), Rot4.West, faction);
                }
            }

            // Torches at the inner sides of the main entrance doors.
            ThingDef lamp = _torchLampDef ?? _standingLampDef;
            if (lamp != null)
            {
                int entranceZ = greatHall.minZ + 1;
                int entCenterX = greatHall.minX + greatHall.Width / 2;
                TryPlaceFurniture(map, lamp, null, new IntVec3(entCenterX - 3, 0, entranceZ), Rot4.North, faction);
                TryPlaceFurniture(map, lamp, null, new IntVec3(entCenterX + 2, 0, entranceZ), Rot4.North, faction);
            }

            // Aisle lighting between pillars.
            if (_torchLampDef != null)
            {
                int top    = greatHall.maxZ - WingHeight - 1;
                int bottom = greatHall.minZ + 3;
                for (int z = bottom + 5; z <= top - 1; z += PillarSpacing)
                {
                    TryPlaceFurniture(map, _torchLampDef, null, new IntVec3(greatHall.minX + 1, 0, z), Rot4.North, faction);
                    TryPlaceFurniture(map, _torchLampDef, null, new IntVec3(greatHall.maxX - 1, 0, z), Rot4.North, faction);
                }
            }
        }

        private static void FurnishBarracks(Map map, CellRect room, Faction faction)
        {
            if (_bedDef == null) return;

            // Two rows of beds against north and south walls with end tables between.
            for (int x = room.minX + 1; x <= room.maxX - 2; x += 3)
            {
                TryPlaceFurniture(map, _bedDef, _bedStuff, new IntVec3(x, 0, room.maxZ - 2), Rot4.South, faction);
                TryPlaceFurniture(map, _bedDef, _bedStuff, new IntVec3(x, 0, room.minZ + 1), Rot4.North, faction);

                // End table beside each bed (offset +2 so it doesn't clip the next bed).
                if (_endTableDef != null)
                {
                    TryPlaceFurniture(map, _endTableDef, _wallStuff, new IntVec3(x + 1, 0, room.maxZ - 2), Rot4.South, faction);
                    TryPlaceFurniture(map, _endTableDef, _wallStuff, new IntVec3(x + 1, 0, room.minZ + 1), Rot4.North, faction);
                }
            }

            // Center lamp + corner lamp so the room doesn't go dark at edges.
            ThingDef lamp = _torchLampDef ?? _standingLampDef;
            TryPlaceFurniture(map, lamp, null, room.CenterCell, Rot4.North, faction);
            TryPlaceFurniture(map, lamp, null, new IntVec3(room.maxX - 2, 0, room.maxZ - 2), Rot4.North, faction);

            // Small planning table center-south for pre-raid briefings.
            if (_headTableDef != null && _chairDef != null)
            {
                int tblX = room.minX + room.Width / 2 - 1;
                int tblZ = room.minZ + 4;
                TryPlaceFurniture(map, _headTableDef, _wallStuff, new IntVec3(tblX, 0, tblZ), Rot4.North, faction);
                TryPlaceFurniture(map, _chairDef, _wallStuff, new IntVec3(tblX - 1, 0, tblZ), Rot4.East,  faction);
                TryPlaceFurniture(map, _chairDef, _wallStuff, new IntVec3(tblX + 2, 0, tblZ), Rot4.West,  faction);
            }
        }

        private static void FurnishArmory(Map map, CellRect room, Faction faction)
        {
            ThingDef lamp = _torchLampDef ?? _standingLampDef;

            // Corner lamps for full coverage.
            TryPlaceFurniture(map, lamp, null, new IntVec3(room.minX + 1, 0, room.maxZ - 2), Rot4.North, faction);
            TryPlaceFurniture(map, lamp, null, new IntVec3(room.maxX - 1, 0, room.maxZ - 2), Rot4.North, faction);
            TryPlaceFurniture(map, lamp, null, new IntVec3(room.minX + 1, 0, room.minZ + 1), Rot4.North, faction);

            // Weapon racks / shelves along the north wall.
            ThingDef rackDef = _weaponRackDef ?? _shelfDef;
            if (rackDef != null)
            {
                for (int x = room.minX + 2; x <= room.maxX - 2; x += 2)
                    TryPlaceFurniture(map, rackDef, _wallStuff, new IntVec3(x, 0, room.maxZ - 2), Rot4.South, faction);
            }

            // Smithing bench along the east wall.
            if (_smithingDef != null)
            {
                int smithZ = room.minZ + room.Height / 2;
                TryPlaceFurniture(map, _smithingDef, _wallStuff, new IntVec3(room.maxX - 2, 0, smithZ), Rot4.West, faction);
            }

            // Storage shelf on the south wall for materials / spare gear.
            if (_shelfDef != null)
            {
                for (int x = room.minX + 2; x <= room.maxX - 2; x += 2)
                    TryPlaceFurniture(map, _shelfDef, _wallStuff, new IntVec3(x, 0, room.minZ + 1), Rot4.North, faction);
            }

            // Central brazier as focal point / heating.
            TryPlaceFurniture(map, _brazierDef, _wallStuff, room.CenterCell, Rot4.North, faction);
        }

        // ----- plaza ----------------------------------------------------------

        private static void BuildPlaza(Map map, CellRect greatHall, Faction faction)
        {
            int northZ = greatHall.minZ - 1;     // first cell south of the wall
            int southZ = northZ - PlazaHeight + 1;
            int centerX = greatHall.minX + greatHall.Width / 2;
            int halfW = PlazaWidth / 2;
            CellRect plaza = CellRect.FromLimits(centerX - halfW, southZ, centerX + halfW, northZ).ClipInsideMap(map);

            // Clear blockers (plants, debris, edifices) and lay flagstone.
            foreach (IntVec3 cell in plaza)
            {
                if (!cell.InBounds(map)) continue;
                var things = new List<Thing>(map.thingGrid.ThingsListAtFast(cell));
                for (int i = 0; i < things.Count; i++)
                {
                    var t = things[i];
                    if (t == null || t.Destroyed) continue;
                    if (t is Pawn) continue;
                    if (t.def.IsEdifice() || t.def.category == ThingCategory.Plant)
                    {
                        try { t.Destroy(DestroyMode.Vanish); }
                        catch { /* swallow */ }
                    }
                }
                map.terrainGrid.SetTerrain(cell, _plazaFloor);
            }

            // Corner braziers framing the plaza.
            TryPlaceFurniture(map, _brazierDef, _wallStuff, new IntVec3(plaza.minX, 0, plaza.minZ), Rot4.North, faction);
            TryPlaceFurniture(map, _brazierDef, _wallStuff, new IntVec3(plaza.maxX, 0, plaza.minZ), Rot4.North, faction);
            TryPlaceFurniture(map, _brazierDef, _wallStuff, new IntVec3(plaza.minX, 0, plaza.maxZ), Rot4.North, faction);
            TryPlaceFurniture(map, _brazierDef, _wallStuff, new IntVec3(plaza.maxX, 0, plaza.maxZ), Rot4.North, faction);
        }

        // ----- placement primitives ------------------------------------------

        private static void TryPlaceWall(Map map, IntVec3 cell, Faction faction)
        {
            if (!cell.InBounds(map)) return;
            // If something already blocks the cell (e.g. natural stone, prior
            // wall placement on a shared column), skip.
            var existing = cell.GetEdifice(map);
            if (existing != null) return;

            try
            {
                var thing = ThingMaker.MakeThing(_wallDef, _wallStuff);
                thing.SetFaction(faction);
                GenSpawn.Spawn(thing, cell, map);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} GuildHallBuilder: wall failed at {cell}: {ex.Message}");
            }
        }

        private static void ReplaceWithDoor(Map map, IntVec3 cell, Faction faction)
        {
            if (_doorDef == null) return;
            if (!cell.InBounds(map)) return;

            var existing = cell.GetEdifice(map);
            if (existing != null && existing.def == _wallDef)
            {
                try { existing.Destroy(DestroyMode.Vanish); }
                catch { return; }
            }
            try
            {
                var door = ThingMaker.MakeThing(_doorDef, _doorStuff);
                door.SetFaction(faction);
                GenSpawn.Spawn(door, cell, map);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} GuildHallBuilder: door failed at {cell}: {ex.Message}");
            }
        }

        private static void TryPlaceFurniture(Map map, ThingDef def, ThingDef stuff, IntVec3 cell, Rot4 rot, Faction faction)
        {
            if (def == null) return;
            if (!cell.InBounds(map)) return;
            if (cell.GetEdifice(map) != null) return;

            // Multi-cell things: bail if footprint clips a wall or another edifice.
            foreach (var occ in GenAdj.OccupiedRect(cell, rot, def.Size))
            {
                if (!occ.InBounds(map)) return;
                if (occ.GetEdifice(map) != null) return;
            }
            try
            {
                ThingDef chosen = stuff;
                if (def.MadeFromStuff && chosen == null) chosen = _wallStuff;
                if (!def.MadeFromStuff) chosen = null;

                var thing = ThingMaker.MakeThing(def, chosen);
                thing.SetFaction(faction);
                GenSpawn.Spawn(thing, cell, map, rot);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} GuildHallBuilder: {def.defName} failed at {cell}: {ex.Message}");
            }
        }
    }
}
