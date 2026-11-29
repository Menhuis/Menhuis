using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>One thing an infected pawn can turn into, and how likely that is relative to the others.</summary>
    public class MutationOption
    {
        public PawnKindDef kind;
        public float weight = 1f;
    }

    public class HediffCompProperties_N4Infection : HediffCompProperties
    {
        /// <summary>Severity at which the infection is terminal: the host is berserk until the infection is gone.</summary>
        public float terminalSeverity = 100f;
        /// <summary>Severity lost per day while not terminal and not eating more tainted food.</summary>
        public float decayPerDay = 4f;
        /// <summary>Extra severity lost per day while the host carries one of the protective serums. Works on terminal infections too.</summary>
        public float serumPurgePerDay = 60f;
        /// <summary>Severity gained per point of nutrition of tainted food.</summary>
        public float severityPerNutrition = 45f;
        /// <summary>Tainted food that has been cooked into a meal counts for this share of the raw amount.</summary>
        public float cookedFactor = 0.6f;
        public List<HediffDef> protectiveHediffs;
        /// <summary>What a terminal host turns into when it dies.</summary>
        public List<MutationOption> mutations;
        /// <summary>How long the body takes to change, in ticks.</summary>
        public int mutationTicks = 420;

        public HediffCompProperties_N4Infection()
        {
            compClass = typeof(HediffComp_N4Infection);
        }
    }

    /// <summary>
    /// The N-4 infection. It builds up as the host eats tainted meat and slowly fades if they stop. At the terminal
    /// severity the host goes permanently berserk, and if they die like that the body changes into one of the N-4 monsters.
    /// </summary>
    public class HediffComp_N4Infection : HediffComp
    {
        private const int StepCap = 2500;
        private const int BerserkCheckInterval = 120;

        private bool terminal;
        private int lastTick = -1;
        private int nextBerserkCheck;
        private int announcedStage;

        public HediffCompProperties_N4Infection Props => (HediffCompProperties_N4Infection)props;

        public bool IsTerminal => terminal;

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            lastTick = Find.TickManager.TicksGame;
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Step();
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            Step();
        }

        // The game may call this every tick or every few ticks depending on version; working from the clock keeps both right.
        private void Step()
        {
            int now = Find.TickManager.TicksGame;
            if (lastTick < 0)
            {
                lastTick = now;
            }
            int elapsed = now - lastTick;
            if (elapsed <= 0)
            {
                return;
            }
            lastTick = now;
            elapsed = elapsed > StepCap ? StepCap : elapsed;

            var pawn = Pawn;
            if (pawn == null || pawn.Dead)
            {
                return;
            }

            bool protectedHost = IsProtected(pawn);
            float perTick = 1f / GenDate.TicksPerDay;

            if (!terminal)
            {
                float loss = Props.decayPerDay + (protectedHost ? Props.serumPurgePerDay : 0f);
                parent.Severity -= loss * elapsed * perTick;
                if (parent.Severity >= Props.terminalSeverity - 0.01f)
                {
                    EnterTerminal();
                }
                else
                {
                    Announce(pawn);
                }
            }
            else if (protectedHost)
            {
                parent.Severity -= Props.serumPurgePerDay * elapsed * perTick;
                if (parent.Severity < Props.terminalSeverity - 0.5f)
                {
                    LeaveTerminal();
                }
            }
            else
            {
                // Terminal means terminal: a tend that was still running cannot pull the host back below it.
                if (parent.Severity < Props.terminalSeverity)
                {
                    parent.Severity = Props.terminalSeverity;
                }
                if (now >= nextBerserkCheck)
                {
                    nextBerserkCheck = now + BerserkCheckInterval;
                    StartBerserk(pawn);
                }
            }
        }

        private bool IsProtected(Pawn pawn)
        {
            var list = Props.protectiveHediffs;
            if (list == null)
            {
                return false;
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && pawn.health.hediffSet.HasHediff(list[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private void Announce(Pawn pawn)
        {
            int stage = parent.CurStageIndex;
            if (stage <= announcedStage)
            {
                return;
            }
            announcedStage = stage;
            if (stage > 0 && pawn.Spawned && (pawn.Faction == Faction.OfPlayer || pawn.IsPrisonerOfColony))
            {
                Messages.Message("Void_N4InfectionStage".Translate(pawn.Named("PAWN"), parent.CurStage.label), pawn, MessageTypeDefOf.NegativeHealthEvent);
            }
        }

        private void EnterTerminal()
        {
            terminal = true;
            var pawn = Pawn;
            StartBerserk(pawn);
            nextBerserkCheck = Find.TickManager.TicksGame + BerserkCheckInterval;
            if (pawn.Spawned && (pawn.Faction == Faction.OfPlayer || pawn.IsPrisonerOfColony))
            {
                Find.LetterStack.ReceiveLetter("Void_N4TerminalLabel".Translate(), "Void_N4TerminalText".Translate(pawn.Named("PAWN")), LetterDefOf.ThreatBig, pawn);
            }
        }

        private void LeaveTerminal()
        {
            terminal = false;
            var pawn = Pawn;
            if (pawn.MentalStateDef == MentalStateDefOf.BerserkPermanent)
            {
                pawn.MentalState.RecoverFromState();
            }
        }

        private static void StartBerserk(Pawn pawn)
        {
            var handler = pawn.mindState?.mentalStateHandler;
            if (handler == null || pawn.MentalStateDef == MentalStateDefOf.BerserkPermanent || pawn.Downed || !pawn.Spawned)
            {
                return;
            }
            handler.TryStartMentalState(MentalStateDefOf.BerserkPermanent, "N-4 infection", forced: true, forceWake: true, transitionSilently: true);
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            BeginMutation();
        }

        public override void Notify_PawnKilled()
        {
            base.Notify_PawnKilled();
            BeginMutation();
        }

        private void BeginMutation()
        {
            if (terminal)
            {
                N4Rebirth.BeginMutation(Pawn, Props);
            }
        }

        public override string CompTipStringExtra => terminal ? "Void_N4TerminalTip".Translate().Resolve() : null;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref terminal, "terminal");
            Scribe_Values.Look(ref lastTick, "lastTick", -1);
            Scribe_Values.Look(ref announcedStage, "announcedStage");
        }
    }
}
