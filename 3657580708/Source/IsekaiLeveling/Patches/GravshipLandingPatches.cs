using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// A landing gravship steps pawns out of its way instead of deleting them.
    ///
    /// PlaceGravshipInMap clears every foundation cell with ClearMode.All, which calls
    /// Destroy() on anything destroyable standing there, pawns included: no death, no
    /// corpse, the pawn simply stops existing. Vanilla mostly avoids it (the landing
    /// spot is reserved while the map generates, and moving the ship onto a humanlike
    /// or a hostile is refused), but a hunt target is spawned once the site map has
    /// finished generating, near the centre, which is where that reserved spot is, and
    /// a calm wild target can be landed on directly. The target vanished, the pack
    /// could never count as defeated because a destroyed pawn is not a dead one, and
    /// the hunt sat there until it failed: "landing by gravship sometimes doesn't
    /// spawn the target".
    ///
    /// Only pawns standing on a foundation cell are moved (those are the cells that
    /// get cleared; pawns beside the hull were never at risk), to the nearest
    /// standable cell off the footprint, with the same teleport skip psycasts use.
    /// Hunt targets, world bosses, Isekai Creatures packs and the player's own animals
    /// all survive the landing. Vanilla's rules for where a ship may land are untouched.
    /// </summary>
    [HarmonyPatch(typeof(GravshipPlacementUtility), nameof(GravshipPlacementUtility.PlaceGravshipInMap))]
    public static class Patch_GravshipLanding_SparePawns
    {
        [HarmonyPrefix]
        public static void Prefix(Gravship gravship, IntVec3 root, Map map)
        {
            try
            {
                if (gravship == null || map == null) return;

                var footprint = new HashSet<IntVec3>();
                foreach (IntVec3 local in gravship.Foundations.Keys)
                    footprint.Add(root + local);
                if (footprint.Count == 0) return;

                IReadOnlyList<Pawn> spawned = map.mapPawns.AllPawnsSpawned;
                List<Pawn> inTheWay = null;
                for (int i = 0; i < spawned.Count; i++)
                {
                    Pawn p = spawned[i];
                    if (p == null || p.Dead || !footprint.Contains(p.Position)) continue;
                    if (inTheWay == null) inTheWay = new List<Pawn>();
                    inTheWay.Add(p);
                }
                if (inTheWay == null) return;

                foreach (Pawn p in inTheWay)
                {
                    if (!TryFindCellClearOf(p.Position, map, footprint, out IntVec3 dest)) continue;
                    p.Position = dest;
                    p.Notify_Teleported();
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Gravship landing could not move pawns out of the way: {ex.Message}");
            }
        }

        /// <summary>
        /// Nearest standable cell off the footprint. While regions are live it must
        /// also reach the map edge, so a pawn is not dropped into a sealed pocket of
        /// rock; during generation, when they are not, the nearest cell is taken as is.
        /// </summary>
        private static bool TryFindCellClearOf(IntVec3 from, Map map, HashSet<IntVec3> footprint, out IntVec3 result)
        {
            bool regionsLive = map.regionAndRoomUpdater.Enabled;
            TraverseParms walk = TraverseParms.For(TraverseMode.PassDoors);
            IntVec3 nearestAny = IntVec3.Invalid;

            IntVec3[] pattern = GenRadial.RadialPattern;   // sorted by distance
            for (int i = 1; i < pattern.Length; i++)
            {
                IntVec3 c = from + pattern[i];
                if (!c.InBounds(map) || footprint.Contains(c) || !c.Standable(map)) continue;

                if (!regionsLive || map.reachability.CanReachMapEdge(c, walk))
                {
                    result = c;
                    return true;
                }
                if (!nearestAny.IsValid) nearestAny = c;
            }

            // Nothing connected to the edge: an enclosed cell still beats deletion.
            result = nearestAny;
            return nearestAny.IsValid;
        }
    }
}
