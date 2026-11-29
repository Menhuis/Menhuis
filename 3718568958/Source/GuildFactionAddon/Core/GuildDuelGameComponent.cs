using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Tracks active Guild Recruitment Duels. Throttled tick (every 60 ticks) checks
    /// each registered duelist's overall health; when it drops below the success
    /// threshold the duelist pacifies and joins the player faction, completing
    /// the associated quest.
    ///
    /// Auto-registered by Verse.Game (any non-abstract GameComponent subclass is
    /// added at game load).
    /// </summary>
    public class GuildDuelGameComponent : GameComponent
    {
        // Pawn HP threshold (overall body health) at which the duelist surrenders.
        public const float SurrenderHealthFraction = 0.40f;
        private const int CheckIntervalTicks = 60;
        // Throttle for the goodwill-threshold scan: every 250 ticks (~4s).
        private const int ReputationCheckIntervalTicks = 250;
        // Goodwill threshold that fires the first guaranteed recruitment quest.
        public const int FirstQuestGoodwillThreshold = 25;

        // Recurring recruitment-duel cadence, in days, once the first offer has
        // been made. Randomized per cycle so offers don't arrive metronomically.
        private const int RecruitMinIntervalDays = 8;
        private const int RecruitMaxIntervalDays = 15;
        // If a scheduled attempt fails its preconditions (goodwill dropped, no
        // leveled colonist, no valid map), retry this soon instead of burning
        // the whole interval.
        private const int RecruitRetryDays = 1;

        private List<GuildDuelTracking> active = new List<GuildDuelTracking>();
        // Becomes true once the +25 goodwill milestone has fired its first quest.
        private bool firstRecruitmentTriggered;
        // Game tick at which the next recurring offer is due. -1 = unscheduled
        // (fresh save, or a legacy save that predates recurring duels).
        private int nextRecruitmentTick = -1;

        public GuildDuelGameComponent(Game game) { }

        public void Register(GuildDuelTracking tracking)
        {
            if (tracking == null) return;
            if (!active.Contains(tracking)) active.Add(tracking);
        }

        public void Unregister(GuildDuelTracking tracking)
        {
            if (tracking == null) return;
            active.Remove(tracking);
        }

        /// <summary>True while any recruitment duel is being tracked.</summary>
        public bool AnyActive => active.Count > 0;

        public bool IsTracking(Pawn pawn)
        {
            if (pawn == null) return false;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i]?.Duelist == pawn) return true;
            }
            return false;
        }

        public override void GameComponentTick()
        {
            int tick = Find.TickManager.TicksGame;

            // Recruitment-duel scheduling (first offer at the goodwill
            // milestone, then recurring on a randomized interval).
            if (tick % ReputationCheckIntervalTicks == 0)
            {
                TickRecruitmentScheduler(tick);
            }

            // Throttle: every 60 ticks (~1 in-game second). HP drops over multiple
            // damage events so checking every second is more than fine and cheap.
            if (active.Count == 0) return;
            if (tick % CheckIntervalTicks != 0) return;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                var t = active[i];
                if (t == null) { active.RemoveAt(i); continue; }

                try
                {
                    if (t.UpdateAndIsFinished())
                    {
                        active.RemoveAt(i);
                    }
                }
                catch (System.Exception ex)
                {
                    Log.Warning($"{GuildFactionMod.LogPrefix} GuildDuel tick error: {ex.Message}");
                    active.RemoveAt(i);
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref active, "active", LookMode.Deep);
            Scribe_Values.Look(ref firstRecruitmentTriggered, "firstRecruitmentTriggered", false);
            Scribe_Values.Look(ref nextRecruitmentTick, "nextRecruitmentTick", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && active == null)
                active = new List<GuildDuelTracking>();
        }

        public static GuildDuelGameComponent Get()
        {
            return Current.Game?.GetComponent<GuildDuelGameComponent>();
        }

        /// <summary>Exposed for debug commands: resets the one-shot milestone flag.</summary>
        public void ResetFirstRecruitmentFlag()  { firstRecruitmentTriggered = false; nextRecruitmentTick = -1; }

        /// <summary>Debug helper: make the next recurring offer due immediately.</summary>
        public void ForceRecruitmentDueNow() { nextRecruitmentTick = Find.TickManager.TicksGame; }

        /// <summary>Ticks until the next scheduled offer, or -1 if unscheduled.</summary>
        public int TicksUntilNextRecruitment =>
            nextRecruitmentTick < 0 ? -1 : System.Math.Max(0, nextRecruitmentTick - Find.TickManager.TicksGame);

        /// <summary>Exposed for debug commands: marks the milestone as fired.</summary>
        public void MarkFirstRecruitmentTriggered() { firstRecruitmentTriggered = true; }

        /// <summary>
        /// Drives recruitment-duel offers. The storyteller can never select this
        /// incident on its own (see GuildIncidentScheduler for why), so the
        /// cadence is owned here:
        ///
        ///   • First offer fires as soon as the player reaches the +25 goodwill
        ///     milestone and the incident's own preconditions pass.
        ///   • Afterwards a new offer is scheduled every 8-15 days.
        ///   • A due attempt whose preconditions fail (goodwill dropped, no
        ///     leveled colonist, no valid map) retries the next day rather than
        ///     waiting out another full interval.
        /// </summary>
        private void TickRecruitmentScheduler(int tick)
        {
            // Phase 1 — the initial goodwill milestone.
            if (!firstRecruitmentTriggered)
            {
                Faction guild = GuildIncidentScheduler.GetGuild();
                if (guild == null) return;
                if (guild.PlayerGoodwill < FirstQuestGoodwillThreshold) return;

                if (GuildIncidentScheduler.TryFire("GuildFaction_RecruitmentDuel"))
                {
                    firstRecruitmentTriggered = true;
                    ScheduleNextRecruitment(tick);
                }
                return;
            }

            // Phase 2 — recurring offers. Legacy saves reach here with no
            // schedule stored, so seed one from the current tick.
            if (nextRecruitmentTick < 0)
            {
                ScheduleNextRecruitment(tick);
                return;
            }
            if (tick < nextRecruitmentTick) return;

            if (GuildIncidentScheduler.TryFire("GuildFaction_RecruitmentDuel"))
                ScheduleNextRecruitment(tick);
            else
                nextRecruitmentTick = tick + RecruitRetryDays * GenDate.TicksPerDay;
        }

        private void ScheduleNextRecruitment(int tick)
        {
            int days = Rand.RangeInclusive(RecruitMinIntervalDays, RecruitMaxIntervalDays);
            nextRecruitmentTick = tick + days * GenDate.TicksPerDay;
        }
    }

    /// <summary>
    /// Per-duel tracker — references the duelist and the QuestPart so the
    /// GameComponent tick can drive both the surrender check and quest end.
    /// </summary>
    public class GuildDuelTracking : IExposable
    {
        public Pawn Duelist;
        public QuestPart_GuildRecruitmentDuel QuestPart;

        public GuildDuelTracking() { }

        public GuildDuelTracking(Pawn duelist, QuestPart_GuildRecruitmentDuel questPart)
        {
            Duelist = duelist;
            QuestPart = questPart;
        }

        /// <summary>
        /// Returns true when the tracker should be removed (duel resolved or invalid).
        /// </summary>
        public bool UpdateAndIsFinished()
        {
            // Quest gone or no longer ongoing → drop.
            if (QuestPart == null || QuestPart.quest == null
                || QuestPart.quest.State != RimWorld.QuestState.Ongoing)
                return true;

            if (Duelist == null) return true;

            // Death is handled via QuestPart.Notify_PawnKilled. Drop here if we missed it.
            if (Duelist.Dead)
            {
                QuestPart.OnDuelistDied();
                return true;
            }

            // Despawned (left the map / abandoned the duel).
            if (!Duelist.Spawned)
            {
                // Be lenient: only fail if the pawn is genuinely gone, not mid-teleport.
                if (Duelist.MapHeld == null)
                {
                    QuestPart.OnDuelistFled();
                    return true;
                }
                return false;
            }

            // Health-based surrender: pacify the duelist and complete the quest.
            float healthPct = Duelist.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
            if (healthPct <= GuildDuelGameComponent.SurrenderHealthFraction)
            {
                QuestPart.OnDuelistSurrendered();
                return true;
            }

            // Downed counts as a win even if HP is still above the threshold
            // (e.g. a single shot to the head that doesn't drop summary HP much).
            if (Duelist.Downed)
            {
                QuestPart.OnDuelistSurrendered();
                return true;
            }

            return false;
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref Duelist, "duelist");
            // QuestPart is a member of Quest.parts — Scribe_References can't resolve
            // QuestParts directly, so we reattach during PostLoad via the QuestManager.
            int questId = QuestPart?.quest?.id ?? -1;
            int partIndex = -1;
            if (QuestPart != null && QuestPart.quest != null)
                partIndex = QuestPart.quest.PartsListForReading.IndexOf(QuestPart);

            Scribe_Values.Look(ref questId, "questId", -1);
            Scribe_Values.Look(ref partIndex, "partIndex", -1);

            if (Scribe.mode == LoadSaveMode.PostLoadInit && questId >= 0 && partIndex >= 0)
            {
                var quest = Find.QuestManager?.QuestsListForReading?
                    .Find(q => q.id == questId);
                if (quest != null && partIndex < quest.PartsListForReading.Count)
                {
                    QuestPart = quest.PartsListForReading[partIndex] as QuestPart_GuildRecruitmentDuel;
                }
            }
        }
    }
}
