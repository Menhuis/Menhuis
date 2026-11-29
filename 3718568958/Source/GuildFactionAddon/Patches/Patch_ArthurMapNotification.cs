using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace GuildFactionAddon.Patches
{
    /// <summary>
    /// When Arthur Excalibur (SSS hero) spawns on any map, send a one-time
    /// neutral notification letter so the player knows the legendary hero is present.
    /// Notifies once per map to avoid spam.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
    public static class Pawn_SpawnSetup_ArthurNotification
    {
        private static readonly HashSet<int> _notifiedMapIds = new HashSet<int>();

        [HarmonyPostfix]
        public static void Postfix(Pawn __instance, Map map, bool respawningAfterLoad)
        {
            try
            {
                if (respawningAfterLoad) return;
                if (map == null || __instance == null) return;

                // Quick faction gate — skip 99.9% of pawns instantly
                if (__instance.Faction?.def?.defName != GuildRosterWorldComponent.GuildFactionDefName)
                    return;

                var roster = GuildRosterWorldComponent.Get();
                if (roster == null) return;

                var leoRecord = roster.GetLeo();
                if (leoRecord == null || leoRecord.pawn != __instance) return;

                // Only notify once per map
                if (!_notifiedMapIds.Add(map.uniqueID)) return;

                Find.LetterStack?.ReceiveLetter(
                    "GuildFaction_ArthurSighted_Title".Translate(),
                    "GuildFaction_ArthurSighted_Desc".Translate(),
                    LetterDefOf.NeutralEvent,
                    new LookTargets(__instance));
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Arthur notification failed: {ex.Message}");
            }
        }

        public static void ClearCache() => _notifiedMapIds.Clear();
    }
}
