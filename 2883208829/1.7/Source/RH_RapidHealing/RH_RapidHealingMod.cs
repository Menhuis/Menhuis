using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RH_RapidHealing
{
    /// <summary>
    /// Healing is queued by the hediff comps and carried out here, after the pawn's hediff list has finished
    /// ticking. Changing a pawn's hediffs from inside its own hediff tick would modify the list being walked.
    /// </summary>
    public class RapidHealingComp : GameComponent
    {
        public List<Hediff> hediff_Regenerations = new List<Hediff>();

        public RapidHealingComp()
        {
        }

        public RapidHealingComp(Game game)
        {
        }

        public override void GameComponentTick()
        {
            if (hediff_Regenerations.Count == 0)
            {
                return;
            }
            // Work through a snapshot so anything queued while healing waits for the next tick.
            var queued = new List<Hediff>(hediff_Regenerations);
            hediff_Regenerations.Clear();
            for (int i = 0; i < queued.Count; i++)
            {
                var hediff = queued[i];
                if (hediff?.pawn?.health?.hediffSet == null || !hediff.pawn.health.hediffSet.hediffs.Contains(hediff))
                {
                    continue; // removed (or pawn gone) since it was queued
                }
                hediff.TryGetComp<HediffComp_Regen>()?.TryHealRandomPart();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref hediff_Regenerations, "hediff_Regenerations", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                hediff_Regenerations ??= new List<Hediff>();
                hediff_Regenerations.RemoveAll(h => h == null);
            }
        }

        public static void Queue(Hediff hediff)
        {
            var comp = Current.Game?.GetComponent<RapidHealingComp>();
            if (comp != null && !comp.hediff_Regenerations.Contains(hediff))
            {
                comp.hediff_Regenerations.Add(hediff);
            }
        }
    }

    public class HediffComp_Regen : HediffComp
    {
        private static readonly List<BodyPartRecord> tmpMissingParts = new List<BodyPartRecord>();
        private static readonly List<Hediff> tmpToRemove = new List<Hediff>();

        public virtual void TryHealRandomPart()
        {
            var pawn = Pawn;
            var hediffSet = pawn.health.hediffSet;

            // Permanent scars first. Go through RemoveHediff so caches, comps and notifications are updated.
            tmpToRemove.Clear();
            var hediffs = hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                var comp = hediffs[i].TryGetComp<HediffComp_GetsPermanent>();
                if (comp != null && comp.IsPermanent)
                {
                    tmpToRemove.Add(hediffs[i]);
                }
            }
            RemoveAll(pawn, tmpToRemove);

            tmpMissingParts.Clear();
            var parts = pawn.RaceProps.body.AllParts;
            for (int i = 0; i < parts.Count; i++)
            {
                if (hediffSet.PartIsMissing(parts[i]))
                {
                    tmpMissingParts.Add(parts[i]);
                }
            }
            if (tmpMissingParts.Count > 0)
            {
                pawn.health.RestorePart(tmpMissingParts.RandomElement(), null, true);
            }
            tmpMissingParts.Clear();
        }

        protected static void RemoveAll(Pawn pawn, List<Hediff> toRemove)
        {
            for (int i = 0; i < toRemove.Count; i++)
            {
                pawn.health.RemoveHediff(toRemove[i]);
            }
            toRemove.Clear();
        }
    }

    /// <summary>
    /// The nerotonin-2b serum. Healing is passive: old scars fade one at a time, and a lost limb grows back over
    /// days as a visible "regrowing" condition that draws on the host's food reserves. Nothing is restored instantly.
    /// </summary>
    public class HediffCompProperties_Regeneration : HediffCompProperties
    {
        /// <summary>Ticks between looking for missing parts and scars to deal with.</summary>
        public int checkIntervalTicks = 250;
        /// <summary>Ticks between one old scar fading and the next.</summary>
        public int scarFadeTicks = 15000;
        /// <summary>How many limbs or organs can be regrowing at the same time.</summary>
        public int maxRegrowing = 2;
        public HediffDef regrowthHediff;

        public HediffCompProperties_Regeneration()
        {
            compClass = typeof(HediffComp_Regeneration);
        }
    }

    public class HediffComp_Regeneration : HediffComp
    {
        private static readonly List<Hediff_MissingPart> tmpMissing = new List<Hediff_MissingPart>();

        private int lastCheck = -1;
        private int nextScarFade;

        public override bool CompShouldRemove => false;

        private HediffCompProperties_Regeneration Props => props as HediffCompProperties_Regeneration ?? DefaultProps;
        private static readonly HediffCompProperties_Regeneration DefaultProps = new HediffCompProperties_Regeneration();

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Check();
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            Check();
        }

        private void Check()
        {
            int now = Find.TickManager.TicksGame;
            if (lastCheck >= 0 && now - lastCheck < Props.checkIntervalTicks)
            {
                return;
            }
            // Spread pawns over different ticks on the first run.
            if (lastCheck < 0)
            {
                lastCheck = now - Rand.Range(0, Props.checkIntervalTicks);
                return;
            }
            lastCheck = now;

            var pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.health?.hediffSet == null)
            {
                return;
            }
            StartRegrowth(pawn);
            FadeScar(pawn, now);
        }

        private void StartRegrowth(Pawn pawn)
        {
            var def = Props.regrowthHediff ?? RegrowthDefs.Regrowth;
            if (def == null)
            {
                return;
            }
            var hediffSet = pawn.health.hediffSet;
            int growing = 0;
            for (int i = 0; i < hediffSet.hediffs.Count; i++)
            {
                if (hediffSet.hediffs[i] is Hediff_LimbRegrowth)
                {
                    growing++;
                }
            }
            if (growing >= Props.maxRegrowing)
            {
                return;
            }

            tmpMissing.Clear();
            foreach (var missing in hediffSet.GetMissingPartsCommonAncestors())
            {
                tmpMissing.Add(missing);
            }
            for (int i = 0; i < tmpMissing.Count && growing < Props.maxRegrowing; i++)
            {
                var part = tmpMissing[i].Part;
                if (part == null || IsGrowing(hediffSet, part))
                {
                    continue;
                }
                var regrowth = (Hediff_LimbRegrowth)HediffMaker.MakeHediff(def, pawn);
                regrowth.Begin(part);
                pawn.health.AddHediff(regrowth);
                growing++;
            }
            tmpMissing.Clear();
        }

        private static bool IsGrowing(HediffSet hediffSet, BodyPartRecord part)
        {
            for (int i = 0; i < hediffSet.hediffs.Count; i++)
            {
                if (hediffSet.hediffs[i] is Hediff_LimbRegrowth regrowth && regrowth.target == part)
                {
                    return true;
                }
            }
            return false;
        }

        private void FadeScar(Pawn pawn, int now)
        {
            if (now < nextScarFade)
            {
                return;
            }
            var hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                var permanent = hediffs[i].TryGetComp<HediffComp_GetsPermanent>();
                if (permanent != null && permanent.IsPermanent)
                {
                    pawn.health.RemoveHediff(hediffs[i]);
                    break;
                }
            }
            nextScarFade = now + Props.scarFadeTicks;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref nextScarFade, "nextScarFade");
        }
    }

    internal static class RegrowthDefs
    {
        private static HediffDef regrowth;
        private static HediffDef tender;

        public static HediffDef Regrowth => regrowth ?? (regrowth = DefDatabase<HediffDef>.GetNamedSilentFail("RH2_N2bRegrowth"));
        public static HediffDef Tender => tender ?? (tender = DefDatabase<HediffDef>.GetNamedSilentFail("RH2_N2bTenderTissue"));
    }

    public class HediffCompProperties_LimbRegrowth : HediffCompProperties
    {
        /// <summary>Ticks of regrowth per point of the part's health. A 30 hp arm takes 30 x this.</summary>
        public int ticksPerHealth = 5000;
        public int minTicks = 45000;
        public int maxTicks = 300000;
        /// <summary>Food need burnt per day while growing, as a share of a full bar.</summary>
        public float foodPerDay = 0.4f;
        /// <summary>Below this much food the growth stalls.</summary>
        public float minFood = 0.08f;

        public HediffCompProperties_LimbRegrowth()
        {
            compClass = typeof(HediffComp_LimbRegrowth);
        }
    }

    /// <summary>A limb or organ growing back. The part counts as missing until this finishes, then it is restored whole.</summary>
    public class Hediff_LimbRegrowth : HediffWithComps
    {
        public BodyPartRecord target;
        public float progress;
        public int totalTicks = 150000;

        public override string LabelBase => target != null ? "RH_RegrowingPart".Translate(target.Label).Resolve() : base.LabelBase;

        public override string LabelInBrackets => progress.ToStringPercent();

        public override string TipStringExtra
        {
            get
            {
                string text = base.TipStringExtra;
                if (target != null)
                {
                    text += "RH_RegrowthTip".Translate(progress.ToStringPercent(), Mathf.Max(0, Mathf.RoundToInt((1f - progress) * totalTicks)).ToStringTicksToPeriod()).Resolve();
                }
                return text;
            }
        }

        public void Begin(BodyPartRecord part)
        {
            target = part;
            progress = 0f;
            var props = def.CompProps<HediffCompProperties_LimbRegrowth>() ?? new HediffCompProperties_LimbRegrowth();
            float health = part.def.GetMaxHealth(pawn);
            totalTicks = Mathf.Clamp(Mathf.RoundToInt(health * props.ticksPerHealth), props.minTicks, props.maxTicks);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_BodyParts.Look(ref target, "target");
            Scribe_Values.Look(ref progress, "progress");
            Scribe_Values.Look(ref totalTicks, "totalTicks", 150000);
        }
    }

    public class HediffComp_LimbRegrowth : HediffComp
    {
        private int lastTick = -1;

        private Hediff_LimbRegrowth Regrowth => (Hediff_LimbRegrowth)parent;
        private HediffCompProperties_LimbRegrowth Props => (HediffCompProperties_LimbRegrowth)props;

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

        private void Step()
        {
            int now = Find.TickManager.TicksGame;
            if (lastTick < 0)
            {
                lastTick = now;
            }
            int elapsed = Mathf.Min(now - lastTick, 2500);
            if (elapsed <= 0)
            {
                return;
            }
            lastTick = now;

            var pawn = Pawn;
            var regrowth = Regrowth;
            if (pawn.Dead || regrowth.target == null)
            {
                return;
            }
            // Something else already fixed the part (surgery, a prosthetic, another serum): nothing left to grow.
            if (!pawn.health.hediffSet.PartIsMissing(regrowth.target))
            {
                pawn.health.RemoveHediff(parent);
                return;
            }

            var food = pawn.needs?.food;
            if (food != null)
            {
                if (food.CurLevelPercentage < Props.minFood)
                {
                    return; // starving: the body has nothing to build with
                }
                food.CurLevel = Mathf.Max(0f, food.CurLevel - Props.foodPerDay * food.MaxLevel * elapsed / GenDate.TicksPerDay);
            }

            regrowth.progress += elapsed / (float)regrowth.totalTicks;
            if (regrowth.progress >= 1f)
            {
                Finish(pawn, regrowth);
            }
        }

        private void Finish(Pawn pawn, Hediff_LimbRegrowth regrowth)
        {
            var part = regrowth.target;
            pawn.health.RemoveHediff(parent);
            pawn.health.RestorePart(part, null, true);
            var tender = RegrowthDefs.Tender;
            if (tender != null)
            {
                pawn.health.AddHediff(tender, part);
            }
            if (pawn.Faction == Faction.OfPlayer && pawn.Spawned)
            {
                Messages.Message("RH_LimbRegrown".Translate(pawn.Named("PAWN"), part.Label), pawn, MessageTypeDefOf.PositiveEvent);
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref lastTick, "lastTick", -1);
        }
    }

    public class HediffComp_RapidHealing : HediffComp_Regen
    {
        private const int HealIntervalTicks = 240;
        private const int QuietTicksRequired = 2 * GenDate.TicksPerHour;

        private static HashSet<HediffDef> infections;

        public int lastHarmTick;

        public override bool CompShouldRemove => false;

        /// <summary>Tendable, immunizable, potentially lethal diseases. Built once instead of per hediff per heal.</summary>
        private static HashSet<HediffDef> Infections
        {
            get
            {
                if (infections == null)
                {
                    infections = new HashSet<HediffDef>();
                    foreach (var def in DefDatabase<HediffDef>.AllDefsListForReading)
                    {
                        if (def.tendable && def.lethalSeverity > 0f
                            && def.HasComp(typeof(HediffComp_TendDuration)) && def.HasComp(typeof(HediffComp_Immunizable)))
                        {
                            infections.Add(def);
                        }
                    }
                }
                return infections;
            }
        }

        public override void Notify_PawnPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.Notify_PawnPostApplyDamage(dinfo, totalDamageDealt);
            lastHarmTick = Find.TickManager.TicksGame;
        }

        public override void TryHealRandomPart()
        {
            base.TryHealRandomPart();
            var tmp = new List<Hediff>();
            var hediffs = Pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (Infections.Contains(hediffs[i].def))
                {
                    tmp.Add(hediffs[i]);
                }
            }
            RemoveAll(Pawn, tmp);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            // Severity 0 = recently harmed (healing paused), 1 = active.
            float wanted = Find.TickManager.TicksGame < lastHarmTick + QuietTicksRequired ? 0f : 1f;
            if (parent.Severity != wanted)
            {
                parent.Severity = wanted;
            }
            if (wanted == 1f && Pawn.IsHashIntervalTick(HealIntervalTicks))
            {
                RapidHealingComp.Queue(parent);
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref lastHarmTick, "lastHarmTick");
        }
    }
}
