using System;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace GuildFactionAddon
{
    /// <summary>
    /// No allied "reinforcements" for a recruitment duel.
    ///
    /// The candidate walks onto the home map as a one-pawn raid from a faction
    /// that is hostile to everyone, so to vanilla the duel IS a raid: once the
    /// threat passes 120 combat power (a B-rank candidate alone is 170) the
    /// storyteller's ally assistance can send an Ally's war party. At 75 goodwill
    /// that Ally is the Guild itself, so the same Guild that asked for a fair,
    /// non-lethal fight showed up to help annihilate its own recruit, and any kill
    /// they made cost the player goodwill.
    ///
    /// Vanilla's threat sum is recounted WITHOUT tracked duelists. A real raid
    /// that lands during a duel still gets help exactly as before; a duel alone
    /// no longer calls for any. The comms console's "call for aid" bypasses this
    /// worker check, so a player who asks for help on purpose still gets it.
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_RaidFriendly), "CanFireNowSub")]
    public static class Patch_RaidFriendly_RecruitmentDuel
    {
        /// <summary>Vanilla's threshold in IncidentWorker_RaidFriendly.CanFireNowSub.</summary>
        private const float VanillaThreatThreshold = 120f;

        [HarmonyPostfix]
        public static void Postfix(IncidentParms parms, ref bool __result)
        {
            if (!__result) return;

            try
            {
                var duels = GuildDuelGameComponent.Get();
                if (duels == null || !duels.AnyActive) return;
                if (!(parms?.target is Map map)) return;

                float power = 0f;
                foreach (IAttackTarget target in map.attackTargetsCache.TargetsHostileToColony)
                {
                    if (!GenHostility.IsActiveThreatToPlayer(target)) continue;
                    if (!(target is Pawn pawn) || duels.IsTracking(pawn)) continue;
                    power += pawn.kindDef.combatPower;
                }

                if (power <= VanillaThreatThreshold) __result = false;
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"{GuildFactionMod.LogPrefix} Duel ally-assistance gate failed; vanilla rule kept. {ex.Message}", 0x6D1E1A);
            }
        }
    }
}
