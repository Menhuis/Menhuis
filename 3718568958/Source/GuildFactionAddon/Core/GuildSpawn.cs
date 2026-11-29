using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Puts a guild pawn on a map, or takes it off again in one piece.
    ///
    /// GenSpawn.Spawn runs every comp's PostSpawnSetup, other mods' included. When one
    /// throws, the pawn is left ON the map (drawn, ticked, targetable) without the
    /// trackers it only receives at the end of its own SpawnSetup, and it then throws on
    /// every frame and every tick. The spawn sites here already caught the exception;
    /// what they did not do is take the half-made pawn back off the map.
    ///
    /// A roster member is a persistent character: <c>keep</c> sends it back to the world
    /// instead of destroying it.
    /// </summary>
    internal static class GuildSpawn
    {
        private static readonly HashSet<string> reported = new HashSet<string>();

        /// <summary>True when the pawn is on the map and whole.</summary>
        public static bool TrySpawn(Pawn pawn, IntVec3 cell, Map map, Rot4 rot, bool keep = false)
        {
            if (pawn == null || map == null) return false;
            try
            {
                GenSpawn.Spawn(pawn, cell, map, rot);
                return true;
            }
            catch (Exception ex)
            {
                // Thrown by a patch that runs AFTER SpawnSetup: the pawn is whole, leave it.
                bool whole = pawn.Spawned && pawn.pather != null && pawn.jobs != null;
                string race = pawn.def?.defName ?? "?";
                if (reported.Add(race + (whole ? "+" : "-")))
                    Log.Warning($"{GuildFactionMod.LogPrefix} Spawning {pawn.LabelShortCap} ({race}) threw an error"
                                + (whole ? " after it was placed; keeping it. " : " while it was being placed; it was taken off the map. ")
                                + "This comes from another mod's code running on that pawn. " + ex);
                if (whole) return true;

                try
                {
                    if (!pawn.Destroyed)
                    {
                        // DeSpawn expects the trackers SpawnSetup never got to make.
                        if (pawn.Spawned) PawnComponentsUtility.AddComponentsForSpawn(pawn);
                        if (!keep) pawn.Destroy();
                        else
                        {
                            if (pawn.Spawned) pawn.DeSpawn();
                            if (!pawn.IsWorldPawn()) Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
                        }
                    }
                }
                catch (Exception ex2)
                {
                    if (pawn.Spawned)
                        Log.Error($"{GuildFactionMod.LogPrefix} {pawn.LabelShortCap} failed to spawn and could not be taken off the map either. {ex2}");
                }
                return false;
            }
        }
    }
}
