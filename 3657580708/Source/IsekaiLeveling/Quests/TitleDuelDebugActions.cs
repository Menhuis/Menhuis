using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using Verse;

namespace IsekaiLeveling.Quests
{
    /// <summary>
    /// Debug actions for the title duel system.
    /// Dev Mode &gt; Debug Actions &gt; Isekai.
    ///
    /// These exist because the real trigger is a 1-in-60 roll per titled pawn per day, so a
    /// duel is roughly a yearly event and effectively untestable by waiting. Every action
    /// here routes through the tracker's own <c>TryStartDuel</c>, so what gets exercised is
    /// the shipping path rather than a parallel test-only one.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class TitleDuelDebugActions
    {
        /// <summary>
        /// Click a colonist to have a rival challenge them at the title they actually hold.
        /// A pawn below Saint is challenged at Saint so the flow can still be tested; the
        /// challenger is mirrored from their real stats either way, so the fight stays fair
        /// to what the pawn actually is.
        /// </summary>
        [DebugAction("Isekai", "Title duel: challenge pawn",
            actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void ChallengePawn(Pawn pawn)
        {
            var tracker = TitleDuelTracker.Get();
            if (tracker == null)
            {
                Messages.Message("No title duel tracker on this game.", MessageTypeDefOf.RejectInput);
                return;
            }

            string failure = tracker.ForceChallenge(pawn);
            if (failure != null)
                Messages.Message(failure, MessageTypeDefOf.RejectInput);
        }

        /// <summary>
        /// Click a colonist, then pick which tier is contested. This is the one to use for
        /// reading the four justification variants, since each tier has its own reason the
        /// rival came, and God in particular is written as rivalry rather than ambition.
        /// </summary>
        [DebugAction("Isekai", "Title duel: challenge pawn at tier...",
            actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void ChallengePawnAtTier(Pawn pawn)
        {
            var tracker = TitleDuelTracker.Get();
            if (tracker == null || pawn == null) return;

            var options = new List<DebugMenuOption>();
            for (TitleTier t = IsekaiBuildTitles.FirstDisciplineTier; t <= TitleTier.God; t++)
            {
                TitleTier captured = t;
                string label = IsekaiBuildTitles.TierWord(captured);
                options.Add(new DebugMenuOption(label, DebugMenuOptionMode.Action, () =>
                {
                    string failure = tracker.ForceChallenge(pawn, captured);
                    if (failure != null)
                        Messages.Message(failure, MessageTypeDefOf.RejectInput);
                }));
            }
            Find.WindowStack.Add(new Dialog_DebugOptionListLister(options));
        }

        /// <summary>Everything the tracker currently believes, plus who is eligible right now.</summary>
        [DebugAction("Isekai", "Title duel: status",
            actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DuelStatus()
        {
            var tracker = TitleDuelTracker.Get();
            if (tracker == null)
            {
                Messages.Message("No title duel tracker on this game.", MessageTypeDefOf.RejectInput);
                return;
            }
            Log.Message(tracker.DescribeState());
            Messages.Message("Title duel status written to the log.", MessageTypeDefOf.TaskCompletion);
        }

        /// <summary>
        /// Skip the 15-day wait to see the withdrawal letter, the one outcome that is
        /// otherwise only reachable by ignoring a quest for a quadrum.
        /// </summary>
        [DebugAction("Isekai", "Title duel: expire challenge now",
            actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void ExpireChallenge()
        {
            var tracker = TitleDuelTracker.Get();
            if (tracker == null) return;
            Messages.Message(
                tracker.ExpireNow()
                    ? "Challenge deadline pulled to now; the rival withdraws shortly."
                    : "No challenge is pending.",
                MessageTypeDefOf.TaskCompletion);
        }

        /// <summary>Cancel a duel outright: despawn the rival, clear the site, reset state.</summary>
        [DebugAction("Isekai", "Title duel: abort current",
            actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void AbortDuel()
        {
            TitleDuelTracker.Get()?.AbortCurrent();
        }

        /// <summary>
        /// Wipe the 30-day per-pawn cooldown so the same champion can be challenged again
        /// straight after a duel concludes.
        /// </summary>
        [DebugAction("Isekai", "Title duel: clear cooldowns",
            actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void ClearDuelCooldowns()
        {
            var tracker = TitleDuelTracker.Get();
            if (tracker == null) return;
            tracker.ClearCooldowns();
            Messages.Message("Title duel cooldowns cleared.", MessageTypeDefOf.TaskCompletion);
        }
    }
}
