using System;
using System.Collections.Generic;
using IsekaiLeveling.Quests;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Fires the Hero's Party Visit quest when:
    ///   • The Adventurer's Guild faction exists and is non-hostile.
    ///   • Player goodwill with the Guild is at least 75 (prestige milestone).
    ///   • The Hero (Leo), Guild Master, and at least 2 S-rank members are all
    ///     alive and currently in the world pawn pool (i.e. not on a map already).
    ///
    /// Wraps the offer in a 3-day acceptance window mirroring the Recruitment
    /// Duel pattern (QuestPart_Delay + QuestPart_OfferExpiry).
    /// </summary>
    public class IncidentWorker_GuildHeroVisit : IncidentWorker
    {
        private const int MinGoodwillRequired = 75;
        private const int MinSRankCompanions = 2;

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            try
            {
                if (!(parms.target is Map map)) return false;
                if (!map.IsPlayerHome) return false;
                if (map.mapPawns?.FreeColonistsCount == null
                    || map.mapPawns.FreeColonistsCount <= 0) return false;

                var guild = Find.FactionManager?.FirstFactionOfDef(
                    DefDatabase<FactionDef>.GetNamedSilentFail(
                        GuildRosterWorldComponent.GuildFactionDefName));
                if (guild == null) return false;
                if (guild.HostileTo(Faction.OfPlayer)) return false;
                if (guild.PlayerGoodwill < MinGoodwillRequired) return false;

                // Not while a recruitment duel is offered or running: the visiting party
                // would fight the candidate, in a duel the Guild calls one-on-one.
                if (GuildQuestGates.AnyOfferedOrOngoing<QuestPart_GuildRecruitmentDuel>()) return false;

                var registry = GuildRosterWorldComponent.Get();
                if (registry == null) return false;

                var leo = registry.GetLeo();
                var gm = registry.GetGuildMaster();
                if (leo == null || !leo.isAlive || leo.pawn == null || leo.pawn.Dead || leo.pawn.Spawned) return false;
                if (gm == null || !gm.isAlive || gm.pawn == null || gm.pawn.Dead || gm.pawn.Spawned) return false;

                int sRankAvailable = 0;
                foreach (var rec in registry.GetByRank(GuildRank.S))
                {
                    if (rec == null || !rec.isAlive) continue;
                    var p = rec.pawn;
                    if (p == null || p.Dead || p.Spawned) continue;
                    sRankAvailable++;
                    if (sRankAvailable >= MinSRankCompanions) break;
                }
                return sRankAvailable >= MinSRankCompanions;
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Hero visit gate failed: {ex.Message}");
                return false;
            }
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            try
            {
                if (!(parms.target is Map map)) return false;
                CreateVisitQuest(map);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} Hero visit incident execution failed: {ex}");
                return false;
            }
        }

        private static void CreateVisitQuest(Map homeMap)
        {
            var quest = Quest.MakeRaw();
            quest.name = "GuildFaction_HeroVisit_QuestName".Translate();
            quest.appearanceTick = Find.TickManager.TicksGame;

            quest.root = DefDatabase<QuestScriptDef>.GetNamedSilentFail(
                             "GuildFaction_HeroVisitQuestScript")
                      ?? DefDatabase<QuestScriptDef>.GetNamedSilentFail(
                             "OpportunitySite_ItemStash");
            quest.challengeRating = 4;
            quest.description = "GuildFaction_HeroVisit_QuestDesc".Translate();

            var part = new QuestPart_GuildHeroVisit
            {
                targetMap = homeMap,
                inSignalEnable = quest.InitiateSignal,
            };
            quest.AddPart(part);

            // 3-day acceptance window.
            int offerExpiryTicks = GenDate.TicksPerDay * 3;
            string offerExpiredSig = quest.AddedSignal + ".OfferExpired";
            quest.acceptanceExpireTick = Find.TickManager.TicksGame + offerExpiryTicks;

            quest.AddPart(new QuestPart_Delay
            {
                delayTicks = offerExpiryTicks,
                outSignalsCompleted = new List<string> { offerExpiredSig },
                expiryInfoPart = "GuildFaction_HeroVisit_OfferExpiry".Translate(),
                expiryInfoPartTip = "GuildFaction_HeroVisit_OfferExpiry_Tip".Translate()
            });
            quest.AddPart(new QuestPart_OfferExpiry
            {
                inSignal = offerExpiredSig,
                offerOnly = true
            });

            Find.QuestManager.Add(quest);

            var guild = Find.FactionManager?.FirstFactionOfDef(
                DefDatabase<FactionDef>.GetNamedSilentFail(
                    GuildRosterWorldComponent.GuildFactionDefName));

            Find.LetterStack.ReceiveLetter(
                "GuildFaction_HeroVisit_Offer_Title".Translate(),
                "GuildFaction_HeroVisit_Offer_Desc".Translate(),
                LetterDefOf.PositiveEvent,
                lookTargets: GlobalTargetInfo.Invalid,
                relatedFaction: guild,
                quest: quest);

            Log.Message($"{GuildFactionMod.LogPrefix} Created Hero's Visit quest offer.");
        }
    }
}
