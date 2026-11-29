using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace IsekaiLeveling
{
    /// <summary>
    /// Puts a quest pawn on the map, or takes it off again in one piece.
    ///
    /// GenSpawn.Spawn runs every comp's PostSpawnSetup, other mods' included, and one of
    /// them throwing does not un-spawn the pawn: it leaves it ON the map (drawn, ticked, a
    /// valid target) without the trackers a pawn only receives at the end of its own
    /// SpawnSetup. A pawn like that throws on every frame it is drawn and on every tick,
    /// and so does whatever tries to attack it. Bounty targets, duel rivals and boss
    /// escorts are humanlikes of whatever race the player's other mods add, so they are
    /// exactly the pawns this happens to (first seen on a dungeon survivor of a modded
    /// race; Isekai Dungeons has the same rule in its own DungeonSpawn).
    /// </summary>
    internal static class SafeSpawn
    {
        private static readonly HashSet<string> reported = new HashSet<string>();

        /// <summary>True when the pawn is on the map and whole. False: it was destroyed, carry on without it.</summary>
        public static bool TrySpawn(Pawn pawn, IntVec3 cell, Map map, Rot4 rot)
        {
            if (pawn == null || map == null) return false;
            try
            {
                GenSpawn.Spawn(pawn, cell, map, rot);
                return true;
            }
            catch (Exception ex)
            {
                // Thrown by a patch that runs AFTER SpawnSetup: the pawn is whole, keep it.
                bool whole = pawn.Spawned && pawn.pather != null && pawn.jobs != null;
                Report(pawn, ex, whole);
                if (whole) return true;

                try
                {
                    if (!pawn.Destroyed)
                    {
                        // DeSpawn expects the trackers SpawnSetup never got to make.
                        if (pawn.Spawned) PawnComponentsUtility.AddComponentsForSpawn(pawn);
                        pawn.Destroy();
                    }
                }
                catch (Exception ex2)
                {
                    if (pawn.Spawned)
                        Log.Error($"[Isekai Leveling] A pawn that failed to spawn ({pawn.LabelShortCap}) could not be removed either. {ex2}");
                }
                return false;
            }
        }

        private static void Report(Pawn pawn, Exception ex, bool kept)
        {
            string race = pawn.def?.defName ?? "?";
            if (!reported.Add(race + (kept ? "+" : "-"))) return;

            Log.Warning($"[Isekai Leveling] Spawning a {pawn.kindDef?.defName} ({race}) threw an error"
                        + (kept ? " after it was placed; keeping it. " : " while it was being placed; it was removed. ")
                        + "This comes from another mod's code running on that pawn. " + ex);
        }
    }
}
