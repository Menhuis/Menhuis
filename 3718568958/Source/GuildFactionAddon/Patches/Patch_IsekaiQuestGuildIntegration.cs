using System;
using System.Linq;
using HarmonyLib;
using IsekaiLeveling.Quests;
using IsekaiLeveling.WorldBoss;
using RimWorld;
using Verse;

namespace GuildFactionAddon.Patches
{
    // ── Part 1: Goodwill reward on Isekai quest completion ────────────────

    [HarmonyPatch(typeof(Quest), "End")]
    public static class Quest_End_GuildGoodwill
    {
        [HarmonyPostfix]
        public static void Postfix(Quest __instance, QuestEndOutcome outcome)
        {
            try
            {
                if (outcome != QuestEndOutcome.Success) return;

                var parts = __instance?.PartsListForReading;
                if (parts == null) return;

                bool isIsekaiQuest = false;
                bool isWorldBoss = false;

                for (int i = 0; i < parts.Count; i++)
                {
                    var part = parts[i];
                    if (part is QuestPart_IsekaiLocalHunt || part is QuestPart_IsekaiWorldHunt)
                    {
                        isIsekaiQuest = true;
                        break;
                    }
                    if (part is QuestPart_WorldBoss)
                    {
                        isIsekaiQuest = true;
                        isWorldBoss = true;
                        break;
                    }
                }

                if (!isIsekaiQuest) return;

                var guildFaction = GuildFactionUtility.GetGuildFaction();
                if (guildFaction == null) return;
                if (guildFaction.HostileTo(Faction.OfPlayer)) return;

                int goodwill = isWorldBoss ? 15 : GetGoodwillFromRating(__instance.challengeRating);

                guildFaction.TryAffectGoodwillWith(
                    Faction.OfPlayer,
                    goodwill,
                    canSendMessage: true,
                    canSendHostilityLetter: false);

                Log.Message($"{GuildFactionMod.LogPrefix} Isekai quest completed — +{goodwill} goodwill with Adventurer's Guild.");
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Quest goodwill reward failed: {ex.Message}");
            }
        }

        private static int GetGoodwillFromRating(int challengeRating)
        {
            switch (challengeRating)
            {
                case 1: return 3;   // F/E hunts
                case 2: return 5;   // D/C hunts
                case 3: return 8;   // B/A expeditions
                case 4: return 12;  // S/SS raids
                case 5: return 15;  // SSS / World Boss
                default: return 5;
            }
        }
    }

    // ── Part 2: Block Isekai quests while Guild is hostile ────────────────

    [HarmonyPatch(typeof(IncidentWorker_IsekaiHunt), "CanFireNowSub")]
    public static class IncidentWorker_IsekaiHunt_HostileBlock
    {
        private static bool _hostileWarningShown;

        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (!__result) return; // already blocked by base logic

            try
            {
                var guildFaction = GuildFactionUtility.GetGuildFaction();
                if (guildFaction == null) return;
                if (!guildFaction.HostileTo(Faction.OfPlayer)) return;

                __result = false;

                if (!_hostileWarningShown)
                {
                    _hostileWarningShown = true;
                    Find.LetterStack?.ReceiveLetter(
                        "GuildFaction_QuestsBlocked_Title".Translate(),
                        "GuildFaction_QuestsBlocked_Desc".Translate(),
                        LetterDefOf.NegativeEvent);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Hunt hostile-block check failed: {ex.Message}");
            }
        }

        public static void ResetWarning() => _hostileWarningShown = false;
    }

    [HarmonyPatch(typeof(IncidentWorker_WorldBoss), "CanFireNowSub")]
    public static class IncidentWorker_WorldBoss_HostileBlock
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (!__result) return;

            try
            {
                var guildFaction = GuildFactionUtility.GetGuildFaction();
                if (guildFaction == null) return;
                if (!guildFaction.HostileTo(Faction.OfPlayer)) return;

                __result = false;
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} WorldBoss hostile-block check failed: {ex.Message}");
            }
        }
    }

    // ── Shared Guild faction lookup (cached) ─────────────────────────────

    public static class GuildFactionUtility
    {
        private static Faction _cached;
        private static int _cacheExpireTick = -1;

        public static Faction GetGuildFaction()
        {
            int tick = Find.TickManager?.TicksGame ?? -1;
            if (_cached != null && tick >= 0 && tick < _cacheExpireTick)
                return _cached;

            _cached = Find.FactionManager?.AllFactionsListForReading?
                .FirstOrDefault(f => f.def?.defName == GuildRosterWorldComponent.GuildFactionDefName);
            _cacheExpireTick = tick + 2500; // cache ~1 in-game hour
            return _cached;
        }

        public static void ClearCache()
        {
            _cached = null;
            _cacheExpireTick = -1;
        }
    }
}
