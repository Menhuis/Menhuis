using HarmonyLib;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>Pawns that are not on a map (swallowed, in containers) do not run their job tracker.</summary>
    [HarmonyPatch(typeof(Pawn_JobTracker), "JobTrackerTick")]
    public static class Pawn_JobTracker_JobTrackerTick_Patch
    {
        public static bool Prefix(Pawn_JobTracker __instance) => __instance.pawn.Spawned;
    }
}
