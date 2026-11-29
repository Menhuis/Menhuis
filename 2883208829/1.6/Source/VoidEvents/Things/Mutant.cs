using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace VoidEvents
{
    /// <summary>
    /// Monsters heal quickly and do not feel pain (the hediffs are added once, not on every respawn),
    /// keep the state their broken gait is drawn from, and react to fights: they snap round when they spot
    /// someone, throw themselves at their target, flinch when hit, and shake the ground when they are big.
    /// </summary>
    public class Mutant : Pawn
    {
        private const int HurtSoundGap = 70;
        private const int AttackSoundGap = 45;
        private const int NoticeGap = 480;

        // Visual state. Not saved: it only matters for the next few seconds.
        public float gaitSteps;
        public float movePct;
        public float moveBlend;
        public float dirX = 0f;
        public float dirZ = -1f;
        public float bodyWidth = 1f;
        public MutantVisuals visuals;

        /// <summary>0..1, how worked up the monster is. Rises while it has a target.</summary>
        public float aggro;
        public int strikeTick = -9999;
        public float strikeX, strikeZ = 1f;
        public int hitTick = -9999;
        public float hitX, hitZ = 1f, hitSide = 1f;
        public int noticeTick = -9999;
        /// <summary>0..1 while winding up a spray attack.</summary>
        public float charge;
        public float sprayX, sprayZ = 1f;
        public int sprayShotTick = -9999;

        private IntVec3 lastCell = IntVec3.Invalid;
        private int poseTick = -1;
        private MutantPose pose;
        private int lastFoot;
        private int nextGrowl;
        private int nextSmoke;
        private int lastHurtSound = -9999;
        private int lastAttackSound = -9999;
        private int lastNotice = -9999;
        private bool hadTarget;

        /// <summary>Earliest tick the spray may be used again.</summary>
        public int sprayReadyTick;
        private int nextSprayCheck;
        private Verb_AcidSpray sprayVerb;
        private bool sprayVerbChecked;

        /// <summary>True while a spray attack is actually coming out.</summary>
        public bool Spewing => Find.TickManager.TicksGame - sprayShotTick < 9;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            visuals = def.GetModExtension<MutantVisuals>();
            lastCell = Position;
            var graphic = ageTracker?.CurKindLifeStage?.bodyGraphicData;
            bodyWidth = graphic != null ? Mathf.Max(1f, graphic.drawSize.x) : 1f;
            lastFoot = 0;
            nextGrowl = Find.TickManager.TicksGame + Rand.Range(240, 900);
            nextSmoke = Find.TickManager.TicksGame + Rand.Range(10, 60);
            if (!respawningAfterLoad)
            {
                EnsureHediff(VoidDefOf.Void_RapidHealing);
                EnsureHediff(VoidDefOf.Void_Painstopper);
            }
        }

        public override void Tick()
        {
            base.Tick();
            if (visuals != null && Spawned && !Dead)
            {
                UpdateGait();
                UpdateCombat();
                if (VoidSettings.MonsterEffects)
                {
                    UpdateFeedback();
                }
            }
        }

        private void UpdateGait()
        {
            IntVec3 cell = Position;
            if (cell != lastCell)
            {
                int dx = cell.x - lastCell.x;
                int dz = cell.z - lastCell.z;
                int sq = dx * dx + dz * dz;
                if (lastCell.IsValid && sq > 0 && sq <= 2)
                {
                    gaitSteps += 1f;
                    float len = Mathf.Sqrt(sq);
                    dirX = dx / len;
                    dirZ = dz / len;
                }
                lastCell = cell;
            }

            bool walking = pather != null && pather.Moving && !Downed;
            if (walking)
            {
                float pct = pather.MovePercentage;
                movePct = float.IsNaN(pct) || float.IsInfinity(pct) ? 0f : pct;
            }
            float target = walking ? 1f : 0f;
            moveBlend += Mathf.Clamp(target - moveBlend, -0.08f, 0.08f);
        }

        // ------------------------------------------------------------------ fighting

        /// <summary>This monster's acid spray, if its race has one.</summary>
        public Verb_AcidSpray SprayVerb
        {
            get
            {
                if (!sprayVerbChecked || (sprayVerb != null && sprayVerb.caster != this))
                {
                    sprayVerbChecked = true;
                    sprayVerb = null;
                    if (verbTracker != null && def.Verbs != null)
                    {
                        foreach (VerbProperties props in def.Verbs)
                        {
                            if (props.verbClass == typeof(Verb_AcidSpray))
                            {
                                foreach (Verb verb in verbTracker.AllVerbs)
                                {
                                    if (verb is Verb_AcidSpray found)
                                    {
                                        sprayVerb = found;
                                        break;
                                    }
                                }
                                break;
                            }
                        }
                    }
                }
                return sprayVerb;
            }
        }

        public bool HasSprayVerb => SprayVerb != null;

        /// <summary>The spray, if this is a good moment to start one on <paramref name="target"/>.</summary>
        public Verb PickSpray(Thing target)
        {
            Verb_AcidSpray spray = SprayVerb;
            if (spray == null || !Spawned || Downed || target == null || !target.Spawned || target.Map != Map)
            {
                return null;
            }
            if (spray.Bursting || Find.TickManager.TicksGame < sprayReadyTick || stances == null || stances.FullBodyBusy)
            {
                return null;
            }
            float distance = (target.Position - Position).LengthHorizontal;
            if (distance < spray.verbProps.minRange + 0.5f || distance > spray.verbProps.range - 0.5f)
            {
                return null;
            }
            if (!spray.Available() || !spray.CanHitTarget(target))
            {
                return null;
            }
            return spray;
        }

        /// <summary>Called when a spray starts; keeps it from being used again before the given number of ticks.</summary>
        public void Notify_SprayStarted(int cooldownTicks)
        {
            sprayReadyTick = Find.TickManager.TicksGame + cooldownTicks;
        }

        /// <summary>Called when the last burst of a spray has left the monster.</summary>
        public void Notify_SprayFinished(int cooldownTicks)
        {
            sprayReadyTick = Find.TickManager.TicksGame + cooldownTicks;
        }

        /// <summary>
        /// The animal AI never picks a ranged verb that belongs to the race, so the monster starts its own spray
        /// whenever it has a target in the right range band. The AI keeps walking it toward the target meanwhile.
        /// </summary>
        private void TrySpray(int now)
        {
            if (now < nextSprayCheck || !HasSprayVerb)
            {
                return;
            }
            nextSprayCheck = now + 15;
            Thing enemy = mindState?.enemyTarget;
            if (enemy == null && CurJob != null && CurJob.def == JobDefOf.AttackMelee)
            {
                enemy = CurJob.targetA.Thing;
            }
            if (enemy == null || !enemy.HostileTo(this))
            {
                return;
            }
            Verb spray = PickSpray(enemy);
            if (spray != null)
            {
                spray.TryStartCastOn(enemy);
            }
        }

        private void UpdateCombat()
        {
            int now = Find.TickManager.TicksGame;
            bool hasTarget = !Downed && mindState != null && mindState.enemyTarget != null;
            aggro = Mathf.Clamp01(aggro + (hasTarget ? 0.04f : -0.012f));

            if (hasTarget && !hadTarget && now - lastNotice > NoticeGap)
            {
                lastNotice = now;
                noticeTick = now;
                if (VoidSettings.MonsterEffects && visuals.noticeSound != null && MutantFx.NearView(Map, Position, 14))
                {
                    MutantFx.Sound(visuals.noticeSound, Position, Map);
                }
            }
            hadTarget = hasTarget;

            TrySpray(now);

            float wasCharge = charge;
            charge = 0f;
            if (stances?.curStance is Stance_Warmup warm && warm.verb is Verb_AcidSpray spray)
            {
                charge = Mathf.Max(0.02f, spray.WarmupProgress);
                Vector3 to = warm.focusTarg.CenterVector3 - DrawPos;
                SetDirection(ref sprayX, ref sprayZ, to);
                if (wasCharge <= 0f && VoidSettings.MonsterEffects && visuals.chargeSound != null && MutantFx.NearView(Map, Position, 14))
                {
                    MutantFx.Sound(visuals.chargeSound, Position, Map);
                }
            }
        }

        /// <summary>Called by the melee verb whenever this monster swings at something.</summary>
        public void Notify_Strike(LocalTargetInfo target)
        {
            if (visuals == null || !Spawned)
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            strikeTick = now;
            if (target.IsValid)
            {
                SetDirection(ref strikeX, ref strikeZ, target.CenterVector3 - DrawPos);
            }
            if (VoidSettings.MonsterEffects)
            {
                if (visuals.attackSound != null && now - lastAttackSound > AttackSoundGap && MutantFx.NearView(Map, Position, 10))
                {
                    lastAttackSound = now;
                    MutantFx.Sound(visuals.attackSound, Position, Map);
                }
                if (visuals.stepShake > 0f)
                {
                    MutantFx.Shake(Map, Position, visuals.stepShake * 1.5f);
                }
            }
        }

        /// <summary>Called by the spray verb for every burst of acid.</summary>
        public void Notify_SprayShot(Vector3 direction)
        {
            sprayShotTick = Find.TickManager.TicksGame;
            SetDirection(ref sprayX, ref sprayZ, direction);
        }

        public override void PostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostApplyDamage(dinfo, totalDamageDealt);
            if (visuals == null || !Spawned || Dead || totalDamageDealt < 1f)
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            hitTick = now;
            float angle = dinfo.Instigator != null ? dinfo.Angle : Rand.Range(0f, 360f);
            hitX = Mathf.Sin(angle * Mathf.Deg2Rad);
            hitZ = Mathf.Cos(angle * Mathf.Deg2Rad);
            hitSide = Rand.Bool ? 1f : -1f;
            if (VoidSettings.MonsterEffects && visuals.hurtSound != null && totalDamageDealt >= 4f
                && now - lastHurtSound > HurtSoundGap && MutantFx.NearView(Map, Position, 10))
            {
                lastHurtSound = now;
                MutantFx.Sound(visuals.hurtSound, Position, Map, 0.9f);
            }
        }

        private static void SetDirection(ref float x, ref float z, Vector3 v)
        {
            float len = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            if (len > 0.01f)
            {
                x = v.x / len;
                z = v.z / len;
            }
        }

        // ------------------------------------------------------------------ noise and dust

        private void UpdateFeedback()
        {
            int now = Find.TickManager.TicksGame;
            MutantVisuals v = visuals;

            // Footfalls: whenever the walk cycle passes a whole step.
            if (moveBlend > 0.5f && !Downed)
            {
                int foot = Mathf.FloorToInt((gaitSteps + movePct) * v.stride);
                if (foot > lastFoot)
                {
                    lastFoot = foot;
                    Footfall();
                }
                else if (foot < lastFoot)
                {
                    lastFoot = foot;
                }
            }

            if (now < nextGrowl && now < nextSmoke)
            {
                return;
            }

            // Growls come at random while the monster is up and about.
            if (now >= nextGrowl)
            {
                float gap = v.growlEvery > 0f ? v.growlEvery : 0f;
                nextGrowl = gap > 0f ? now + (int)(gap * 60f * Rand.Range(0.6f, 1.5f)) : int.MaxValue;
                if (gap > 0f && v.growlSound != null && !Downed && (moveBlend > 0.2f || aggro > 0.2f) && MutantFx.NearView(Map, Position, 16))
                {
                    MutantFx.Sound(v.growlSound, Position, Map);
                }
            }

            // Smoke and spores drift off the body.
            if (now >= nextSmoke)
            {
                if (v.smoke > 0f)
                {
                    nextSmoke = now + Mathf.Max(6, (int)(60f / v.smoke * Rand.Range(0.7f, 1.4f)));
                    if (moveBlend > 0.2f && MutantFx.NearView(Map, Position, 4))
                    {
                        Vector3 at = MutantFx.Around(DrawPos, bodyWidth * 0.3f);
                        MutantFx.Puff(Map, at, v.smokeSize, MutantFx.SporeColor);
                    }
                }
                else
                {
                    nextSmoke = int.MaxValue;
                }
            }
        }

        private void Footfall()
        {
            MutantVisuals v = visuals;
            if (!MutantFx.NearView(Map, Position, 12))
            {
                return;
            }
            if (v.stepSound != null)
            {
                MutantFx.Sound(v.stepSound, Position, Map);
            }
            if (v.stepDust > 0)
            {
                Vector3 centre = DrawPos;
                float spread = bodyWidth * 0.22f;
                for (int i = 0; i < v.stepDust; i++)
                {
                    Vector3 at = MutantFx.Around(centre, spread);
                    MutantFx.Puff(Map, at, v.stepDustSize * Rand.Range(0.7f, 1.2f), MutantFx.DustColor);
                }
            }
            if (v.stepShake > 0f)
            {
                MutantFx.Shake(Map, Position, v.stepShake);
            }
        }

        // ------------------------------------------------------------------ drawing

        /// <summary>The pose for this tick. Computed once per tick however many render nodes ask for it.</summary>
        public bool TryGetPose(out MutantPose result)
        {
            result = MutantPose.Neutral;
            if (visuals == null)
            {
                return false;
            }
            int now = Find.TickManager.TicksGame;
            if (poseTick != now)
            {
                pose = MutantMotion.Evaluate(this, visuals, now);
                poseTick = now;
            }
            result = pose;
            return true;
        }

        private void EnsureHediff(HediffDef def)
        {
            if (health.hediffSet.GetFirstHediffOfDef(def) == null)
            {
                health.AddHediff(HediffMaker.MakeHediff(def, this));
            }
        }
    }
}
