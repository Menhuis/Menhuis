using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;

namespace KeepConverting
{
    public class GameComponent_ConvertWatcher : GameComponent
    {
        public static bool tickNow = false;
        private List<Pawn> trackedGuides = [];

        public GameComponent_ConvertWatcher(Game game) { }

        public override void FinalizeInit()
        {
            base.FinalizeInit();

            for (int i = trackedGuides.Count - 1; i >= 0; i--)
            {
                Pawn guide = trackedGuides[i];
                CompConvertAuto comp = guide.GetComp<CompConvertAuto>();
                if (comp == null || comp.convertTarget == null)
                {
                    comp?.convertTarget = null;
                    trackedGuides.RemoveAt(i);
                    continue;
                }
            }
        }

        public override void GameComponentTick()
        {
            if (!tickNow && Find.TickManager.TicksGame % KeepConvertingSettings.ticksBetweenChecks != 0)
                return;
            tickNow = false;

            for (int i = trackedGuides.Count - 1; i >= 0; i--)
            {
                Pawn guide = trackedGuides[i];
                CompConvertAuto comp = guide.GetComp<CompConvertAuto>();
                if (comp == null)
                {
                    trackedGuides.RemoveAt(i);
                    continue;
                }
                if (guide.InMentalState)
                {
                    // Don't lose target just because of mental state. Instead just ignore for this tick
                    continue;
                }
                if (guide.DestroyedOrNull() || !guide.Spawned || !guide.IsColonistPlayerControlled || guide.Dead || guide.Ideo == null || guide.Ideo != comp.convertIdeo)
                {
                    comp.convertTarget = null;
                    trackedGuides.RemoveAt(i);
                    continue;
                }

                if (comp?.convertTarget != null && CanUseConvertNow(guide, comp.convertTarget))
                {
                    Ability convertAbility = KeepConvertingUtils.GetIdeoAbility(guide, KeepConvertingUtils.ConvertDef) ?? KeepConvertingUtils.GetIdeoAbility(guide, KeepConvertingUtils.ConvertDefExaltedPriesthood);
                    if (convertAbility == null)
                    {
                        // Probably lost ideology role / ability
                        comp.convertTarget = null;
                        trackedGuides.RemoveAt(i);
                        continue;
                    }
                    CompAbilityEffect_Convert convertComp = convertAbility.comps.OfType<CompAbilityEffect_Convert>().FirstOrDefault();
                    if (convertComp == null)
                    {
                        // Should never happen? Just incase
#if DEBUG
                        Log.Message("[KeepConverting] convertComp is null. This should never happen?");
#endif
                        comp.convertTarget = null;
                        trackedGuides.RemoveAt(i);
                        continue;
                    }

                    LocalTargetInfo localTargetInfo = new LocalTargetInfo(comp.convertTarget);
                    if (convertAbility != null && convertAbility.CanCast && convertAbility.CanApplyOn(localTargetInfo))
                    {
                        Job job = convertAbility.GetJob(comp.convertTarget, LocalTargetInfo.Invalid);
                        guide.jobs.TryTakeOrderedJob(job, JobTag.Misc, true);
                    }
                }

                if (ShouldRemoveAutoConvertTarget(guide, comp.convertTarget, true))
                {
                    // Delete target, if invalid
                    comp.convertTarget = null;
                }
            }
        }

        public bool IsTracked(Pawn pawn)
        {
            return trackedGuides.Contains(pawn);
        }

        // If this returns false, the target is generally invalid and should be removed
        public static bool ShouldRemoveAutoConvertTarget(Pawn guide, Pawn target, bool sendMessage = false)
        {
            if (guide.DestroyedOrNull() || target.DestroyedOrNull())
                return false;

            if (!target.RaceProps.Humanlike)
            {
                if (sendMessage) Messages.Message("KC_RemoveTargetNoHumanlike".Translate(), MessageTypeDefOf.RejectInput);
                return true;
            }
            if (target == guide)
            {
                if (sendMessage) Messages.Message("KC_RemoveTargetSelf".Translate(), MessageTypeDefOf.RejectInput);
                return true;
            }
            if (target.Dead)
            {
                if (sendMessage) Messages.Message("KC_RemoveTargetDeadTarget".Translate(), MessageTypeDefOf.RejectInput);
                return true;
            }
            if (target.InCryptosleep)
            {
                if (sendMessage) Messages.Message("KC_RemoveTargetCryptosleepTarget".Translate(), MessageTypeDefOf.RejectInput);
                return true;
            }
            if (target.HostileTo(guide))
            {
                if (sendMessage) Messages.Message("KC_RemoveTargetHostileTarget".Translate(), MessageTypeDefOf.RejectInput);
                return true;
            }
            if (target.Ideo == guide.Ideo)
            {
                if (sendMessage) Messages.Message("KC_RemoveTargetTargetHasSameIdeology".Translate(), MessageTypeDefOf.RejectInput);
                return true;
            }
            return false;
        }

        // This also returns false for temporary reasons
        public static bool CanUseConvertNow(Pawn guide, Pawn target)
        {
            if (guide.DestroyedOrNull() || !guide.IsColonistPlayerControlled || guide.Ideo == null || guide.Dead || guide.Drafted || guide.Downed || guide.Crawling || guide.InMentalState || guide.CurJobDef == JobDefOf.LayDown) return false;
            if (target.DestroyedOrNull()) return false;
            if (guide.health?.State != PawnHealthState.Mobile) return false;
            if (!KeepConvertingSettings.allowWakingUpTarget && !target.Awake()) return false;

            if (target.Map == null || target.Map != guide.Map || !target.Position.IsValid || !target.Spawned) return false;

            if (KeepConvertingSettings.skipWhenConversionRitualOffPenalty)
            {
                Precept_Ritual ritualConversion = guide?.Ideo?.GetAllPreceptsOfType<Precept_Ritual>()?.FirstOrDefault(ritual => ritual.def.defName == "Conversion");
                if (ritualConversion != null && !ritualConversion.RepeatPenaltyActive) return false;
            }

            if (KeepConvertingSettings.limitDistanceToTriggerAutoConvert && guide.Position.DistanceTo(target.Position) > KeepConvertingSettings.maxDistanceToTriggerAutoConvert)
            {
                return false;
            }
            Area area = guide.playerSettings?.EffectiveAreaRestrictionInPawnCurrentMap;
            if (area != null && !area[target.Position])
            {
                return false;
            }

            if (!guide.CanReach(target, PathEndMode.InteractionCell, Danger.None))
            {
                return false;
            }

            Ability convertAbility = KeepConvertingUtils.GetIdeoAbility(guide, KeepConvertingUtils.ConvertDef) ?? KeepConvertingUtils.GetIdeoAbility(guide, KeepConvertingUtils.ConvertDefExaltedPriesthood);
            if (convertAbility == null)
                return false;

            CompAbilityEffect_Convert convertComp = convertAbility.comps?.OfType<CompAbilityEffect_Convert>()?.FirstOrDefault();
            if (convertComp == null)
                return false;

            return convertAbility.CanCast && convertComp.Valid(new LocalTargetInfo(target));
        }

        public void RegisterPawn(Pawn p)
        {
            if (!trackedGuides.Contains(p))
                trackedGuides.Add(p);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref trackedGuides, "trackedGuides", LookMode.Reference);
        }
    }
}