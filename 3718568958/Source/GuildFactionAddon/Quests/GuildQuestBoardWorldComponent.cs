using System;
using System.Collections.Generic;
using System.Linq;
using IsekaiLeveling;
using IsekaiLeveling.Quests;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using System.Runtime.CompilerServices;

namespace GuildFactionAddon
{
    /// <summary>
    /// World-scope component that maintains the daily Quest Board: a pre-rolled list
    /// of available Guild quests that the player can browse and accept on demand
    /// from the Guild Hall settlement gizmo. Refreshes once per in-game day.
    /// </summary>
    public class GuildQuestBoardWorldComponent : WorldComponent
    {
        public const int QuestsPerDay = 5;
        public const int DayTicks = 60000;

        private List<GuildQuestBoardEntry> entries = new List<GuildQuestBoardEntry>();
        private int lastRefreshDay = -1;

        public GuildQuestBoardWorldComponent(World world) : base(world) { }

        public List<GuildQuestBoardEntry> Entries => entries;

        public int CurrentDay => Find.TickManager.TicksGame / DayTicks;

        public int TicksUntilNextRefresh
        {
            get
            {
                int now = Find.TickManager.TicksGame;
                int nextDayTick = (CurrentDay + 1) * DayTicks;
                return Mathf.Max(0, nextDayTick - now);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref entries, "entries", LookMode.Deep);
            Scribe_Values.Look(ref lastRefreshDay, "lastRefreshDay", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && entries == null)
                entries = new List<GuildQuestBoardEntry>();
        }

        public static GuildQuestBoardWorldComponent Get()
        {
            return Find.World?.GetComponent<GuildQuestBoardWorldComponent>();
        }

        /// <summary>
        /// Refresh the board if a new day has begun, or if forced.
        /// Returns true if the entries were re-rolled.
        ///
        /// Once per day, full stop: an EMPTY board is not a reason to re-roll. The old
        /// guard also refreshed whenever the list was empty, so accepting every entry,
        /// closing the board and opening it again rolled a fresh set on the same day,
        /// and the board handed out quests without limit. The empty board now says what
        /// its text always promised ("come back tomorrow"). The day is only spent when
        /// the roll actually ran: with no home map yet, the next open tries again.
        /// </summary>
        public bool TryRefresh(bool force = false)
        {
            int day = CurrentDay;
            if (!force && day == lastRefreshDay) return false;

            try
            {
                if (!RollDailyEntries()) return false;
                lastRefreshDay = day;
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Quest board refresh failed: {ex.Message}");
                return false;
            }
        }

        public void RemoveEntry(GuildQuestBoardEntry entry)
        {
            if (entry == null) return;
            entries.Remove(entry);
        }

        public void ClearAll()
        {
            entries.Clear();
            lastRefreshDay = -1;
        }

        // ── Roll logic ────────────────────────────────────────────────

        /// <summary>Rolls today's entries. False when there is no home map to roll for.</summary>
        // Harmony-patched by Isekai Creatures (board injection). Never inlined, so the patch always runs:
        // RimWorld 1.7's runtime only guarantees that for the game's own methods.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool RollDailyEntries()
        {
            entries.Clear();

            Map map = Find.Maps?.FirstOrDefault(m => m != null && m.IsPlayerHome);
            if (map == null) return false;

            // Determine floor, cap & weights for this day.
            QuestRank minRank = MinBoardRank();
            QuestRank maxRank = DetermineMaxRank(map);
            if (maxRank < minRank) maxRank = minRank;
            int goodwill = GetGuildGoodwill();

            for (int i = 0; i < QuestsPerDay; i++)
            {
                QuestRank rank = RollRank(minRank, maxRank, goodwill);
                bool isBounty = (int)rank >= (int)QuestRank.C && Rand.Chance(0.40f);

                PawnKindDef kind = isBounty
                    ? IncidentWorker_IsekaiHunt.SelectHostilePawnForRank(rank)
                    : IncidentWorker_IsekaiHunt.SelectCreatureForRank(rank, 0f);

                if (kind == null)
                {
                    // Bounty pool can be empty in early game — fall back to creature hunt.
                    if (isBounty)
                    {
                        isBounty = false;
                        kind = IncidentWorker_IsekaiHunt.SelectCreatureForRank(rank, 0f);
                    }
                    if (kind == null) continue;
                }

                float xp = IncidentWorker_IsekaiHunt.CalculateXPReward(rank, kind.combatPower);
                float silver = IncidentWorker_IsekaiHunt.CalculateSilverReward(rank, kind.combatPower);

                entries.Add(new GuildQuestBoardEntry
                {
                    rank = rank,
                    pawnKindDefName = kind.defName,
                    xpReward = xp,
                    silverReward = silver,
                    isBounty = isBounty,
                });
            }
            return true;
        }

        /// <summary>
        /// The player's "Minimum Quest Rank" (main-mod settings, Guild Quests section).
        ///
        /// The board rolls its own ranks, so it has to apply the floor itself: every roll
        /// used to start at F, and the setting only ever reached the daily quests. Read
        /// the way the main mod's daily hunt reads it (these entries post the same hunt
        /// quests): nothing below the floor, even when the floor is above what the
        /// colony's levels would draw on their own.
        /// </summary>
        private static QuestRank MinBoardRank()
        {
            int floor = IsekaiMod.Settings?.MinQuestRank ?? 0;
            return (QuestRank)Mathf.Clamp(floor, 0, (int)QuestRank.SSS);
        }

        private static QuestRank DetermineMaxRank(Map map)
        {
            var colonists = IsekaiComponent.GetIsekaiPawnsOnMap(map);
            if (colonists == null || colonists.Count == 0) return QuestRank.F;

            float maxLevel = 1f;
            float total = 0f;
            int n = 0;
            for (int i = 0; i < colonists.Count; i++)
            {
                int lvl = IsekaiComponent.GetCached(colonists[i])?.Level ?? 1;
                if (lvl > maxLevel) maxLevel = lvl;
                total += lvl; n++;
            }
            float avg = n > 0 ? total / n : 1f;
            float effective = Mathf.Max(avg, maxLevel * 0.75f);

            if (effective >= 150) return QuestRank.SSS;
            if (effective >= 80)  return QuestRank.SS;
            if (effective >= 50)  return QuestRank.S;
            if (effective >= 35)  return QuestRank.A;
            if (effective >= 22)  return QuestRank.B;
            if (effective >= 14)  return QuestRank.C;
            if (effective >= 11)  return QuestRank.D;
            if (effective >= 6)   return QuestRank.E;
            return QuestRank.F;
        }

        private static int GetGuildGoodwill()
        {
            var guild = Find.FactionManager?.AllFactionsListForReading
                ?.FirstOrDefault(f => f?.def?.defName == GuildRosterWorldComponent.GuildFactionDefName);
            return guild?.PlayerGoodwill ?? 0;
        }

        /// <summary>
        /// Weighted random rank roll over [minRank, maxRank]. Goodwill skews the
        /// distribution toward the upper end: at +0 goodwill the curve is flat-ish,
        /// at +100 goodwill C+ ranks are roughly twice as likely. Ranks under the
        /// floor carry no weight at all, so the five entries spread across the
        /// allowed ranks instead of piling onto the floor.
        /// </summary>
        private static QuestRank RollRank(QuestRank minRank, QuestRank maxRank, int goodwill)
        {
            int min = (int)minRank;
            int max = (int)maxRank;
            float goodwillBonus = 1f + Mathf.Clamp(goodwill, 0, 100) * 0.01f; // up to ×2.0

            float[] weights = new float[max + 1];
            float total = 0f;
            for (int i = min; i <= max; i++)
            {
                // Base curve: low ranks more common, high ranks rarer.
                // F=50 E=45 D=40 C=35 B=30 A=25 S=20 SS=15 SSS=10
                float w = 50f - i * 5f;
                if (i >= (int)QuestRank.C) w *= goodwillBonus;
                weights[i] = w;
                total += w;
            }

            float roll = Rand.Range(0f, total);
            float cum = 0f;
            for (int i = min; i <= max; i++)
            {
                cum += weights[i];
                if (roll <= cum) return (QuestRank)i;
            }
            return maxRank;
        }
    }

    /// <summary>
    /// One row on the Quest Board. Stores the pre-rolled rank and target so the
    /// quest the player accepts matches what they saw on the board.
    /// </summary>
    public class GuildQuestBoardEntry : IExposable
    {
        public QuestRank rank;
        public string pawnKindDefName;
        public float xpReward;
        public float silverReward;
        public bool isBounty;

        public PawnKindDef PawnKind =>
            string.IsNullOrEmpty(pawnKindDefName)
                ? null
                : DefDatabase<PawnKindDef>.GetNamedSilentFail(pawnKindDefName);

        public string RankSuffix => rank.ToString();

        public string QuestKindLabel
        {
            // Harmony-patched by Isekai Creatures (board entry display). Never inlined, so the patch always runs:
            // RimWorld 1.7's runtime only guarantees that for the game's own methods.
            [MethodImpl(MethodImplOptions.NoInlining)]
            get
            {
                if (isBounty) return "GuildFaction_QuestBoard_KindBounty".Translate();
                if ((int)rank >= (int)QuestRank.S)  return "GuildFaction_QuestBoard_KindRaid".Translate();
                if ((int)rank >= (int)QuestRank.B)  return "GuildFaction_QuestBoard_KindExpedition".Translate();
                return "GuildFaction_QuestBoard_KindHunt".Translate();
            }
        }

        /// <summary>One-line flavor text shown under the row title on the board.</summary>
        public string ShortDescription
        {
            // Harmony-patched by Isekai Creatures (board entry display). Never inlined, so the patch always runs:
            // RimWorld 1.7's runtime only guarantees that for the game's own methods.
            [MethodImpl(MethodImplOptions.NoInlining)]
            get
            {
                string target = PawnKind?.LabelCap ?? "creature";
                string key =
                    isBounty                          ? "GuildFaction_QuestBoard_FlavorBounty" :
                    (int)rank >= (int)QuestRank.S     ? "GuildFaction_QuestBoard_FlavorRaid"   :
                    (int)rank >= (int)QuestRank.B     ? "GuildFaction_QuestBoard_FlavorExpedition" :
                                                        "GuildFaction_QuestBoard_FlavorHunt";
                return key.Translate(target);
            }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref rank, "rank", QuestRank.F);
            Scribe_Values.Look(ref pawnKindDefName, "pawnKindDefName");
            Scribe_Values.Look(ref xpReward, "xpReward", 0f);
            Scribe_Values.Look(ref silverReward, "silverReward", 0f);
            Scribe_Values.Look(ref isBounty, "isBounty", false);
        }
    }
}
