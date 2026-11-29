using HarmonyLib;
using RimWorld;
using Verse;

namespace GuildFactionAddon.Patches
{
    /// <summary>
    /// Marks a Guild roster member as dead when any pawn is killed.
    /// No auto-replacement — roster is permadeath per design.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Pawn_Kill_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance)
        {
            if (__instance == null) return;
            try
            {
                var roster = GuildRosterWorldComponent.Get();
                roster?.NotifyPawnKilled(__instance);
            }
            catch (System.Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Pawn_Kill patch failed: {ex.Message}");
            }
        }
    }
}
