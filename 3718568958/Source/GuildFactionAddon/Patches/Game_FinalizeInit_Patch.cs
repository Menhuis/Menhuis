using HarmonyLib;
using Verse;

namespace GuildFactionAddon.Patches
{
    /// <summary>
    /// Fires once per Game.FinalizeInit (both fresh worlds and loaded saves).
    /// GuildRosterWorldComponent.TryGenerateRosterOnce is idempotent via an
    /// internal flag, so calling it unconditionally here is safe.
    /// Also clears per-session caches so stale data from a previous world
    /// does not leak into the new one.
    /// </summary>
    [HarmonyPatch(typeof(Verse.Game), nameof(Verse.Game.FinalizeInit))]
    public static class Game_FinalizeInit_Patch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            try
            {
                // Fail loudly and specifically if the base mod's API drifted
                // out from under the shipped build.
                GuildCompatCheck.RunOnce();

                // Clear per-session caches
                GuildFactionUtility.ClearCache();
                Pawn_SpawnSetup_ArthurNotification.ClearCache();
                IncidentWorker_IsekaiHunt_HostileBlock.ResetWarning();
                GuildFactionMidsaveSpawner.ResetSessionFlag();

                // If the mod was installed mid-save and the faction is missing
                // from the world, prompt the player to spawn it. The dialog is
                // queued for after FinalizeInit completes, so the roster gen
                // below will still run normally for fresh worlds.
                GuildFactionMidsaveSpawner.CheckAndPrompt();

                // Hidden DuelistTemp faction — needed for Recruitment Duels.
                // Silently auto-create if missing (no prompt — it's invisible
                // to the player). Without this, every duel cancels with
                // "the pawn could not reach your colony".
                GuildFactionMidsaveSpawner.EnsureHiddenDuelistFaction();

                var comp = Find.World?.GetComponent<GuildRosterWorldComponent>();
                comp?.TryGenerateRosterOnce();
            }
            catch (System.Exception ex)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} Error in Game.FinalizeInit postfix: {ex}");
            }
        }
    }
}
