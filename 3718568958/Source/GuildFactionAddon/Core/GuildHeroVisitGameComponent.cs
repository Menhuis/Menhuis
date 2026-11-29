using System.Collections.Generic;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Drives per-tick monitoring for active Hero's Visit quests. QuestPart has no
    /// built-in Tick method, so we mirror the GuildDuelGameComponent pattern:
    /// QuestPart_GuildHeroVisit registers itself on accept, unregisters on
    /// resolve, and this component throttle-ticks each active part.
    ///
    /// On game load we rebuild the registry from the QuestManager so the list
    /// survives save/load without needing custom serialization.
    /// </summary>
    public class GuildHeroVisitGameComponent : GameComponent
    {
        // Scheduling cadence for Hero's Visit offers. Long by design — this is
        // the mod's prestige event, not a routine one.
        private const int SchedulerCheckIntervalTicks = 2500; // ~1 in-game hour
        private const int VisitMinIntervalDays = 25;
        private const int VisitMaxIntervalDays = 45;
        private const int VisitRetryDays = 2;
        // Don't even consider an offer before this in-game day.
        private const int VisitEarliestDay = 30;

        private readonly List<QuestPart_GuildHeroVisit> active = new List<QuestPart_GuildHeroVisit>();

        // Game tick at which the next visit offer is due. -1 = unscheduled.
        private int nextVisitTick = -1;

        public GuildHeroVisitGameComponent(Game game) { }

        public static GuildHeroVisitGameComponent Get()
        {
            return Current.Game?.GetComponent<GuildHeroVisitGameComponent>();
        }

        public void Register(QuestPart_GuildHeroVisit part)
        {
            if (part == null) return;
            if (!active.Contains(part)) active.Add(part);
        }

        public void Unregister(QuestPart_GuildHeroVisit part)
        {
            if (part == null) return;
            active.Remove(part);
        }

        /// <summary>
        /// Drives Hero's Visit offers. Like the recruitment duel, the storyteller
        /// can never select this incident on its own (see GuildIncidentScheduler),
        /// so the cadence lives here: one offer every 25-45 days once the colony
        /// is past day 30, gated by the incident's own +75 goodwill and roster
        /// availability checks. Never offered while a visit is already running.
        /// </summary>
        private void TickVisitScheduler(int tick)
        {
            if (active.Count > 0) return;                 // visit in progress
            if (GenDate.DaysPassed < VisitEarliestDay) return;

            if (nextVisitTick < 0)
            {
                ScheduleNextVisit(tick);
                return;
            }
            if (tick < nextVisitTick) return;

            if (GuildIncidentScheduler.TryFire("GuildFaction_HeroVisit"))
                ScheduleNextVisit(tick);
            else
                nextVisitTick = tick + VisitRetryDays * GenDate.TicksPerDay;
        }

        private void ScheduleNextVisit(int tick)
        {
            int days = Rand.RangeInclusive(VisitMinIntervalDays, VisitMaxIntervalDays);
            nextVisitTick = tick + days * GenDate.TicksPerDay;
        }

        /// <summary>Debug helper: make the next visit offer due immediately.</summary>
        public void ForceVisitDueNow() { nextVisitTick = Find.TickManager.TicksGame; }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextVisitTick, "nextVisitTick", -1);
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            // Rebuild registry from currently-ongoing quests.
            active.Clear();
            var quests = Find.QuestManager?.QuestsListForReading;
            if (quests == null) return;
            for (int i = 0; i < quests.Count; i++)
            {
                var q = quests[i];
                if (q == null || q.State != QuestState.Ongoing) continue;
                var parts = q.PartsListForReading;
                for (int j = 0; j < parts.Count; j++)
                {
                    if (parts[j] is QuestPart_GuildHeroVisit hv)
                        active.Add(hv);
                }
            }
        }

        public override void GameComponentTick()
        {
            int tick = Find.TickManager.TicksGame;

            // Offer scheduling. Hourly is plenty for a 25-45 day cadence and
            // keeps this off the per-tick hot path.
            if (tick % SchedulerCheckIntervalTicks == 0)
            {
                TickVisitScheduler(tick);
            }

            // active is empty 99% of the time (visits are weeks apart) — early
            // return makes this effectively free. When a visit IS running, the
            // QuestPart's own Tick does its own % 250 throttle so most of these
            // calls also early-return inside.
            if (active.Count == 0) return;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                var part = active[i];
                if (part == null) { active.RemoveAt(i); continue; }
                if (part.quest == null || part.quest.State != QuestState.Ongoing)
                {
                    active.RemoveAt(i);
                    continue;
                }
                try
                {
                    part.Tick();
                }
                catch (System.Exception ex)
                {
                    Log.Warning($"{GuildFactionMod.LogPrefix} HeroVisit tick error: {ex.Message}");
                    active.RemoveAt(i);
                }
            }
        }
    }
}
