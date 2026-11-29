using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Whenever a Guild roster member changes faction (recruit, prisoner break,
    /// dev-mode force recruit, capture, etc.) immediately re-apply the canonical
    /// rank trait, level, and stat sheet.
    ///
    /// Why: vanilla recruit doesn't reset stats, but several mod paths and edge
    /// cases (Hospitality recruit, Character Editor on join, second-chance stat
    /// rolling triggered by re-spawn after faction switch) can clobber the
    /// component's stat allocation back to a low/random distribution. This
    /// guarantees the visible stat sheet always matches the rank/level the
    /// pawn is supposed to have, no matter what wrote over it.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction))]
    public static class Pawn_SetFaction_GuildHeal
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance, Faction newFaction)
        {
            if (__instance == null) return;

            // The change never happened: a prefix refused it (the base mod's title-duel
            // focus guard, or another mod's), and Harmony runs postfixes regardless.
            // Nothing changed, so there is nothing to heal.
            if (__instance.Faction != newFaction) return;

            try
            {
                var registry = GuildRosterWorldComponent.Get();
                if (registry == null) return;

                var record = registry.FindRecord(__instance);
                if (record == null) return;

                // Re-apply identity (name/hair) and rank/stats. ReassertRank's
                // migration logic regenerates the stat sheet if it's outside
                // the rank's band, otherwise keeps it.
                var identity = GuildIdentities.Get(record.slotIndex);
                if (identity != null)
                {
                    GuildRosterGenerator.ApplyIdentity(__instance, identity);
                }
                GuildRosterGenerator.ReassertRank(__instance, record.rank, record.isLeo, record.isGuildMaster);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} SetFaction heal failed for {__instance?.LabelShortCap}: {ex.Message}");
            }
        }
    }
}
