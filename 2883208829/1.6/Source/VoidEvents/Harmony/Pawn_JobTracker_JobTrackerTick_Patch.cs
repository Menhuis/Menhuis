using HarmonyLib;
using Verse;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>Pawns that are not on a map (swallowed, in containers) do not run their job tracker.</summary>
    [HarmonyPatch(typeof(Pawn_JobTracker), "JobTrackerTick")]
    public static class Pawn_JobTracker_JobTrackerTick_Patch
    {
        // Pawn_JobTracker.pawn is protected and the runtime does not honour IgnoresAccessChecksTo for it
        // (FieldAccessException on every pawn, every tick), so Harmony injects the field instead.
        public static bool Prefix(Pawn ___pawn) => ___pawn == null || ___pawn.Spawned;
    }
}
