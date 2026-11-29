using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace GuildFactionAddon
{
    /// <summary>
    /// When a map is generated for the Guild's settlement (player visit or raid),
    /// move every living roster member onto that map and bind them to a single
    /// LordJob_DefendBase so they actually defend the settlement instead of
    /// idle-wandering off the map edge.
    ///
    /// Roster pawns live in Find.WorldPawns. We pull them out, spawn them near
    /// the map center, and assign them to a defend Lord. RimWorld's normal map
    /// cleanup returns them to the world pawn pool when the map is abandoned.
    /// </summary>
    [HarmonyPatch(typeof(MapGenerator), nameof(MapGenerator.GenerateMap))]
    public static class MapGenerator_GenerateMap_Patch
    {
        // Hold a generous zone around the Hall, but small enough that pawns
        // do not wander to the map edges.
        private const float DefendRadius = 28f;

        [HarmonyPostfix]
        public static void Postfix(Map __result, MapParent parent)
        {
            try
            {
                if (__result == null || parent == null) return;
                if (!(parent is Settlement settlement)) return;
                if (settlement.Faction?.def?.defName != GuildRosterWorldComponent.GuildFactionDefName) return;

                var registry = GuildRosterWorldComponent.Get();
                if (registry == null) return;

                var roster = registry.AllMembers;
                var spawnedPawns = new List<Pawn>(roster.Count);
                IntVec3 defendPoint = ResolveDefendPoint(__result, settlement.Faction);

                for (int i = 0; i < roster.Count; i++)
                {
                    var record = roster[i];
                    if (record == null || !record.isAlive) continue;

                    var pawn = record.pawn;
                    if (pawn == null || pawn.Dead || pawn.Spawned) continue;

                    try
                    {
                        if (Find.WorldPawns.Contains(pawn))
                        {
                            Find.WorldPawns.RemovePawn(pawn);
                        }

                        IntVec3 cell = CellFinder.RandomClosewalkCellNear(defendPoint, __result, 18);
                        if (!cell.IsValid) cell = defendPoint;

                        // keep: roster members are persistent; one that cannot be placed
                        // goes back to the world instead of being left half-made on the map.
                        if (GuildSpawn.TrySpawn(pawn, cell, __result, Rot4.North, keep: true))
                            spawnedPawns.Add(pawn);
                    }
                    catch (Exception innerEx)
                    {
                        Log.Warning($"{GuildFactionMod.LogPrefix} Failed to spawn roster member " +
                                    $"{record.savedName} on Guild map: {innerEx.Message}");
                    }
                }

                if (spawnedPawns.Count > 0)
                {
                    AssignDefendLord(spawnedPawns, settlement.Faction, __result, defendPoint);
                }

                Log.Message($"{GuildFactionMod.LogPrefix} Populated Guild Hall map with {spawnedPawns.Count} roster members.");
            }
            catch (Exception ex)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} MapGenerator_GenerateMap_Patch failed: {ex}");
            }
        }

        /// <summary>
        /// Prefer a Guild-owned building so the lord anchors near the actual Hall
        /// interior. Falls back to the map center when no Guild buildings exist yet.
        /// </summary>
        private static IntVec3 ResolveDefendPoint(Map map, Faction faction)
        {
            if (faction != null && map.listerThings != null)
            {
                var all = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial);
                if (all != null)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (all[i] is Building b && b.Faction == faction && b.Position.IsValid)
                        {
                            return b.Position;
                        }
                    }
                }
            }
            return map.Center;
        }

        private static void AssignDefendLord(List<Pawn> pawns, Faction faction, Map map, IntVec3 defendPoint)
        {
            try
            {
                var lordJob = new LordJob_DefendBase(faction, defendPoint, int.MaxValue, false);
                LordMaker.MakeNewLord(faction, lordJob, map, pawns);

                // Safety cap: clamp each pawn's duty radius so even if the lord toil
                // expands the wander zone, they can't drift to the map edge.
                for (int i = 0; i < pawns.Count; i++)
                {
                    var p = pawns[i];
                    if (p?.mindState?.duty == null) continue;
                    p.mindState.duty.focus = new LocalTargetInfo(defendPoint);
                    if (p.mindState.duty.radius > DefendRadius || p.mindState.duty.radius <= 0f)
                    {
                        p.mindState.duty.radius = DefendRadius;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Failed to create defend Lord for Guild map: {ex.Message}");
            }
        }
    }
}
