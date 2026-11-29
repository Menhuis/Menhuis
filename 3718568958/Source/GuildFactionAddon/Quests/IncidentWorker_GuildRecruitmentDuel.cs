using System;
using System.Collections.Generic;
using IsekaiLeveling;
using IsekaiLeveling.Quests;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Fires Guild Recruitment Duel quest offers when:
    ///   • An Adventurer's Guild faction exists and is non-hostile to the player.
    ///   • Player goodwill with the Guild is at least 25.
    ///   • The colony has at least one IsekaiLeveling-leveled colonist.
    ///
    /// The duelist's rank scales with the colony's highest-ranked colonist
    /// (one tier below the colony max, clamped, with a small random jitter).
    /// </summary>
    public class IncidentWorker_GuildRecruitmentDuel : IncidentWorker
    {
        private const int MinGoodwillRequired = 25;

        // PawnKindDef name template per rank (matches GuildAdventurerKinds.xml).
        private static readonly Dictionary<string, string> KindByRank = new Dictionary<string, string>
        {
            { "F",   "GuildFaction_Adventurer_F" },
            { "E",   "GuildFaction_Adventurer_E" },
            { "D",   "GuildFaction_Adventurer_D" },
            { "C",   "GuildFaction_Adventurer_C" },
            { "B",   "GuildFaction_Adventurer_B" },
            { "A",   "GuildFaction_Adventurer_A" },
            { "S",   "GuildFaction_Adventurer_S" },
            // SS / SSS deliberately excluded — those are the named legendary roster slots.
        };

        // Rank order used for arithmetic. Index aligned to GuildRank enum.
        private static readonly string[] RankOrder = { "F", "E", "D", "C", "B", "A", "S" };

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

                int goodwill = guild.PlayerGoodwill;
                if (goodwill < MinGoodwillRequired) return false;

                // Never alongside a Hero's Visit: the duelist's faction is hostile to
                // everyone, so the visiting Guild party would join a fight the Guild
                // itself calls one-on-one. Counted from the visit's OFFER, not its
                // arrival (see GuildQuestGates). The scheduler retries the next day.
                if (GuildQuestGates.AnyOfferedOrOngoing<QuestPart_GuildHeroVisit>()) return false;

                // Need at least one Isekai-leveled colonist to determine rank scaling.
                bool anyIsekaiColonist = false;
                var colonists = map.mapPawns.FreeColonists;
                for (int i = 0; i < colonists.Count; i++)
                {
                    if (colonists[i]?.GetComp<IsekaiComponent>() != null)
                    {
                        anyIsekaiColonist = true;
                        break;
                    }
                }
                return anyIsekaiColonist;
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Recruitment incident gate failed: {ex.Message}");
                return false;
            }
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            try
            {
                if (!(parms.target is Map map)) return false;

                string colonyRank = GetHighestColonistRankSuffix(map);
                string duelistRank = PickDuelistRank(colonyRank);

                if (!KindByRank.TryGetValue(duelistRank, out var kindName)) return false;
                var kindDef = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName);
                if (kindDef == null) return false;

                CreateRecruitmentQuest(kindDef, duelistRank, map);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} Recruitment incident execution failed: {ex}");
                return false;
            }
        }

        // ── Rank logic ────────────────────────────────────────────────

        private static string GetHighestColonistRankSuffix(Map map)
        {
            int highestLevel = 0;
            var colonists = map.mapPawns.FreeColonists;
            for (int i = 0; i < colonists.Count; i++)
            {
                var p = colonists[i];
                if (p == null) continue;
                var comp = p.GetComp<IsekaiComponent>();
                if (comp == null) continue;
                if (comp.currentLevel > highestLevel) highestLevel = comp.currentLevel;
            }
            return LevelToRankSuffix(highestLevel);
        }

        // Mirrors IsekaiComponent.GetRankFromLevel exactly.
        private static string LevelToRankSuffix(int level)
        {
            if (level >= 401) return "SSS";
            if (level >= 201) return "SS";
            if (level >= 101) return "S";
            if (level >= 51) return "A";
            if (level >= 26) return "B";
            if (level >= 18) return "C";
            if (level >= 11) return "D";
            if (level >= 6) return "E";
            return "F";
        }

        /// <summary>
        /// Pick a duelist rank scaled to the colony's strongest pawn.
        /// SS/SSS colonies are clamped to S — the legendary tiers are never recruitable.
        /// Range: [colony-2, colony], clamped to [F, S].
        /// </summary>
        private static string PickDuelistRank(string colonyRank)
        {
            int colonyIdx = Array.IndexOf(RankOrder, colonyRank);
            if (colonyIdx < 0) colonyIdx = RankOrder.Length - 1; // SS/SSS → treat as S
            int max = Mathf.Min(colonyIdx, RankOrder.Length - 1);
            int min = Mathf.Max(0, max - 2);
            int pick = Rand.RangeInclusive(min, max);
            return RankOrder[pick];
        }

        // ── Quest creation ────────────────────────────────────────────

        private static void CreateRecruitmentQuest(PawnKindDef kindDef, string rankSuffix, Map homeMap)
        {
            var quest = Quest.MakeRaw();
            quest.name = "GuildFaction_RecruitmentDuel_QuestName"
                .Translate(rankSuffix);
            quest.appearanceTick = Find.TickManager.TicksGame;

            quest.root = DefDatabase<QuestScriptDef>.GetNamedSilentFail(
                             "GuildFaction_RecruitmentDuelQuestScript")
                      ?? DefDatabase<QuestScriptDef>.GetNamedSilentFail(
                             "OpportunitySite_ItemStash");
            quest.challengeRating = ChallengeRatingFor(rankSuffix);

            int healthPctDisplay = Mathf.RoundToInt(
                GuildDuelGameComponent.SurrenderHealthFraction * 100f);
            quest.description = "GuildFaction_RecruitmentDuel_QuestDesc".Translate(
                rankSuffix, kindDef.LabelCap, healthPctDisplay.ToString());

            // Core part — drives spawn + tracking.
            var part = new QuestPart_GuildRecruitmentDuel
            {
                duelistKind = kindDef,
                rankSuffix = rankSuffix,
                targetMap = homeMap,
                inSignalEnable = quest.InitiateSignal,
            };
            quest.AddPart(part);

            // Pre-acceptance offer expiry (3 days unaccepted).
            int offerExpiryTicks = GenDate.TicksPerDay * 3;
            string offerExpiredSig = quest.AddedSignal + ".OfferExpired";
            quest.acceptanceExpireTick = Find.TickManager.TicksGame + offerExpiryTicks;

            quest.AddPart(new QuestPart_Delay
            {
                delayTicks = offerExpiryTicks,
                outSignalsCompleted = new List<string> { offerExpiredSig },
                expiryInfoPart = "GuildFaction_RecruitmentDuel_OfferExpiry".Translate(),
                expiryInfoPartTip = "GuildFaction_RecruitmentDuel_OfferExpiry_Tip".Translate()
            });
            quest.AddPart(new QuestPart_OfferExpiry
            {
                inSignal = offerExpiredSig,
                offerOnly = true
            });

            // Post-acceptance completion deadline (5 days to win).
            int completionTicks = GenDate.TicksPerDay * 5;
            string completionExpiredSig = quest.AddedSignal + ".Expired";
            quest.AddPart(new QuestPart_Delay
            {
                delayTicks = completionTicks,
                inSignalEnable = quest.InitiateSignal,
                outSignalsCompleted = new List<string> { completionExpiredSig },
                expiryInfoPart = "GuildFaction_RecruitmentDuel_CompletionExpiry".Translate(),
                expiryInfoPartTip = "GuildFaction_RecruitmentDuel_CompletionExpiry_Tip".Translate()
            });
            quest.AddPart(new QuestPart_OfferExpiry
            {
                inSignal = completionExpiredSig,
                sendLetter = true
            });

            Find.QuestManager.Add(quest);

            Find.LetterStack.ReceiveLetter(
                "GuildFaction_RecruitmentDuel_Offer_Title".Translate(rankSuffix),
                "GuildFaction_RecruitmentDuel_Offer_Desc".Translate(
                    rankSuffix, kindDef.LabelCap, healthPctDisplay.ToString()),
                LetterDefOf.NeutralEvent,
                lookTargets: GlobalTargetInfo.Invalid,
                relatedFaction: null,
                quest: quest);

            Log.Message($"{GuildFactionMod.LogPrefix} Created Guild Recruitment Duel quest (rank {rankSuffix}).");
        }

        private static int ChallengeRatingFor(string suffix)
        {
            switch (suffix)
            {
                case "F":
                case "E": return 1;
                case "D":
                case "C": return 2;
                case "B":
                case "A": return 3;
                case "S": return 4;
                default:  return 2;
            }
        }
    }
}
