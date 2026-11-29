using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using IsekaiLeveling.MobRanking;

namespace IsekaiLeveling.Abilities
{
    /// <summary>
    /// "Aura Feel" — a Conqueror's-Haki-style aura impulse. The caster releases an overwhelming
    /// aura; every non-allied pawn in range of a STRICTLY LOWER rank is overwhelmed and collapses
    /// (fainted), the further below the caster's rank the longer they stay down. Equal-or-higher
    /// ranks resist. Available from rank S. Gated by a cooldown only (no resource cost).
    /// </summary>
    public static class AuraFeel
    {
        // ── Tunables ──
        public const MobRankTier MinRank = MobRankTier.S;   // available from S rank up
        public const int CooldownTicks = 30000;             // ~half an in-game day (player)
        // NPCs get a shorter leash: a raid only lasts minutes, and a half-day cooldown would
        // mean an enemy could realistically never use it more than once ever.
        public const int NpcCooldownTicks = 7500;           // ~3 in-game hours
        public const int BaseDownTicks = 180;               // 3s floor for any downed target
        public const int PerRankGapTicks = 240;             // +4s per rank tier below the caster
        public const int MaxDownTicks = 3600;               // hard cap, 60s
        /// <summary>Rank gap at which the pressure still fells outright. Below this it only weighs.</summary>
        public const int StunRankGap = 3;
        /// <summary>The weight outlasts the stun it replaced: a lesser effect, felt longer.</summary>
        public const int WeightDurationFactor = 4;

        /// <summary>
        /// Impulse radius (cells). Grows SHARPLY with the caster's rank — a higher-ranked pawn
        /// projects their pressure over a far wider area.
        /// </summary>
        public static float RangeFor(MobRankTier rank)
        {
            switch (rank)
            {
                case MobRankTier.Nation: return 46f;
                case MobRankTier.SSS:    return 38f;
                case MobRankTier.SS:     return 28f;
                case MobRankTier.S:      return 19f;
                default:                 return 0f; // below S can't use it
            }
        }

        private static HediffDef _downDef;
        public static HediffDef DownDef =>
            _downDef ?? (_downDef = DefDatabase<HediffDef>.GetNamedSilentFail("Isekai_AuraFeelDown"));

        public static bool RankAllows(IsekaiComponent comp)
            => comp != null && comp.GetRank() >= MinRank;

        // The stun check is not redundant with !Downed: Aura Pressure itself no longer downs its
        // victims (it stuns them, so raids and quests ignore it), so a caster caught in someone
        // else's impulse is stunned but perfectly un-downed. Without this a pressured pawn could
        // still fire back.
        public static bool CanUseNow(Pawn pawn, IsekaiComponent comp)
            => pawn != null && pawn.Spawned && !pawn.Downed && !IsStunned(pawn) && RankAllows(comp);

        public static bool IsStunned(Pawn pawn)
            => pawn?.stances?.stunner?.Stunned ?? false;

        public static int CooldownRemaining(IsekaiComponent comp)
            => comp == null ? 0 : Mathf.Max(0, comp.auraFeelCooldownTick - Find.TickManager.TicksGame);

        /// <summary>Releases the impulse from the caster. Returns silently if it can't fire.</summary>
        public static void Activate(Pawn caster, IsekaiComponent comp)
        {
            try
            {
                if (caster?.Map == null || comp == null) return;
                if (!CanUseNow(caster, comp) || CooldownRemaining(comp) > 0) return;

                int casterRank = (int)comp.GetRank();
                float range = RangeFor(comp.GetRank());
                PlayImpulseVfx(caster, range);


                int downed = 0, weighted = 0, resisted = 0, playerVictims = 0;
                foreach (Thing t in GenRadial.RadialDistinctThingsAround(caster.Position, caster.Map, range, useCenter: true))
                {
                    if (!(t is Pawn target) || target == caster) continue;
                    if (!target.Spawned || target.Dead || target.Downed) continue;
                    if (IsAllyOf(caster, target)) continue;

                    int targetRank = GetPawnRankInt(target);
                    if (targetRank >= casterRank)
                    {
                        resisted++;
                        if (Prefs.DevMode) LogRankDecision(caster, casterRank, target, targetRank, 0);
                        MoteMaker.ThrowText(target.DrawPos, target.Map, "Isekai_AuraFeel_Resisted".Translate(), new Color(0.75f, 0.75f, 0.8f), 2.4f);
                        continue;
                    }

                    int gap = casterRank - targetRank;
                    int ticks = Mathf.Min(MaxDownTicks, BaseDownTicks + gap * PerRankGapTicks);
                    if (Prefs.DevMode) LogRankDecision(caster, casterRank, target, targetRank, ticks);

                    // NERF, from player feedback: flattening EVERYONE weaker read as
                    // overpowered. Within one or two ranks the pressure now WEIGHS instead
                    // of fells: consciousness drops in proportion to the level gap and the
                    // target keeps fighting through it. Only a gap of three ranks or more
                    // still crushes outright, so the full stun is reserved for pawns the
                    // caster genuinely towers over.
                    if (gap >= StunRankGap)
                    {
                        if (ApplyDown(target, ticks))
                        {
                            downed++;
                            if (target.Faction != null && target.Faction.IsPlayer) playerVictims++;
                            // Being crushed into unconsciousness by sheer presence leaves a mark on
                            // anyone who can feel it (matters most for pawns you later recruit).
                            IsekaiMoods.Gain(target, IsekaiMoods.BrokenWill);
                        }
                    }
                    else if (ApplyWeight(comp, target, ticks))
                    {
                        weighted++;
                        MoteMaker.ThrowText(target.DrawPos, target.Map,
                            "Isekai_AuraFeel_Weighted".Translate(), new Color(0.85f, 0.7f, 1f), 2.4f);
                    }
                }

                bool casterIsPlayer = caster.Faction != null && caster.Faction.IsPlayer;
                comp.auraFeelCooldownTick = Find.TickManager.TicksGame
                                            + (casterIsPlayer ? CooldownTicks : NpcCooldownTicks);
                if (downed > 0)
                    IsekaiMoods.Gain(caster, IsekaiMoods.CrushingPresence);

                if (casterIsPlayer)
                {
                    Messages.Message(
                        "Isekai_AuraFeel_Used".Translate(caster.LabelShortCap, downed, weighted, resisted),
                        caster, MessageTypeDefOf.NeutralEvent, historical: false);
                }
                else
                {
                    // An enemy just dropped colonists with nothing but presence — the player
                    // MUST be told why, or pawns appear to faint for no reason. Letter (not a
                    // message) with look targets when our own people went down.
                    AnnounceEnemyUse(caster, playerVictims, resisted);
                }
            }
            catch (System.Exception e)
            {
                Log.Warning($"[Isekai] Aura Feel failed: {e}");
            }
        }

        /// <summary>
        /// Colour of the impulse — the caster's own aura identity, so a Mage's pressure reads
        /// violet and a Paladin's gold. Falls back to their rank colour, then to Haki violet.
        /// </summary>
        private static Color ResolveAuraColor(Pawn caster)
        {
            Color result = new Color(0.72f, 0.5f, 1f, 1f);   // Haki violet fallback
            try
            {
                var comp = IsekaiComponent.GetCached(caster);
                if (comp != null)
                {
                    if (comp.auraDisplayMode == Effects.AuraDisplayMode.Constellation)
                    {
                        var style = Effects.AuraStyleResolver.Resolve(caster);
                        if (style != null) result = style.primary;
                    }
                    else
                    {
                        Color rankColor = Effects.AuraSystem.GetAuraColorForRank(comp.GetRank());
                        if (rankColor.a > 0f) result = rankColor;
                    }
                }

                // Favourite colour wins — same rule the aura renderer uses, so the impulse
                // always matches whatever colour that pawn's aura is actually showing.
                if (IsekaiLevelingSettings.auraUseFavoriteColor && caster.story?.favoriteColor != null)
                {
                    Color fav = caster.story.favoriteColor.color;
                    result = new Color(fav.r, fav.g, fav.b, 1f);
                }
            }
            catch { /* cosmetic only */ }
            return result;
        }

        /// <summary>
        /// Allies of the CASTER are never affected — relative to whoever is releasing the
        /// aura, not to the player. A colonist spares the colony and its allies; a raider
        /// spares their own warband but crushes colonists. (This used to be hardcoded to the
        /// player faction, which would have made enemy casts harmlessly skip your pawns.)
        /// </summary>
        public static bool IsAllyOf(Pawn caster, Pawn target)
        {
            Faction cf = caster.Faction;
            Faction tf = target.Faction;
            if (tf == null) return false;                        // wild animals — always affected
            if (cf == null) return false;                        // factionless caster spares nobody
            if (tf == cf) return true;                           // same faction
            return tf.RelationKindWith(cf) == FactionRelationKind.Ally;
        }

        /// <summary>
        /// Tells the player an enemy used Aura Pressure. A letter (with look targets) when it
        /// actually dropped colonists, otherwise a quiet message so it isn't spammy.
        /// </summary>
        private static void AnnounceEnemyUse(Pawn caster, int playerVictims, int resisted)
        {
            try
            {
                if (playerVictims > 0)
                {
                    Find.LetterStack.ReceiveLetter(
                        "Isekai_AuraFeel_EnemyUsedLabel".Translate(),
                        "Isekai_AuraFeel_EnemyUsed".Translate(caster.LabelShortCap, playerVictims),
                        LetterDefOf.ThreatSmall,
                        new LookTargets(caster));
                }
                else
                {
                    Messages.Message(
                        "Isekai_AuraFeel_EnemyResisted".Translate(caster.LabelShortCap, resisted),
                        caster, MessageTypeDefOf.NeutralEvent, historical: false);
                }
            }
            catch { /* notification is cosmetic — never break the cast */ }
        }

        /// <summary>
        /// Dev-mode record of exactly what the rank gate compared, and which ladder each number
        /// came from.
        ///
        /// Added because the ability is entirely silent: it writes nothing to the log, so a
        /// report of "it hit a same-rank pawn" can be neither confirmed nor refuted after the
        /// fact. The gate reads as strictly correct — equal or higher always resists, and for
        /// two humanlikes both sides come from the same level-derived ladder, since humanlikes
        /// are explicitly excluded from MobRankComponent. If it really does fire on an equal
        /// rank in play, the interesting part is WHICH source disagreed, and that is what this
        /// prints.
        /// </summary>
        private static void LogRankDecision(Pawn caster, int casterRank, Pawn target, int targetRank, int ticks)
        {
            try
            {
                string outcome = ticks > 0 ? $"PRESSURED for {ticks} ticks ({ticks / 60f:F1}s)" : "RESISTED";
                Log.Message(
                    $"[Isekai AuraPressure] {outcome}  " +
                    $"caster {caster.LabelShort} rank={(MobRankTier)casterRank} " +
                    $"(level {caster.GetComp<IsekaiComponent>()?.currentLevel.ToString() ?? "?"}, via IsekaiComponent)  " +
                    $"target {target.LabelShort} rank={(MobRankTier)targetRank} " +
                    $"(level {target.GetComp<IsekaiComponent>()?.currentLevel.ToString() ?? "?"}, " +
                    $"via {RankSourceOf(target)})");
            }
            catch { /* diagnostics must never break the ability */ }
        }

        /// <summary>Which ladder <see cref="GetPawnRankInt"/> actually read for this pawn.</summary>
        private static string RankSourceOf(Pawn p)
        {
            var mob = p.GetComp<MobRankComponent>();
            if (mob != null && mob.IsInitialized) return "MobRankComponent";
            return p.GetComp<IsekaiComponent>() != null ? "IsekaiComponent" : "fallback F";
        }

        /// <summary>Rank of any pawn: mob rank if present, else isekai level-rank, else F (weakest).</summary>
        public static int GetPawnRankInt(Pawn p)
        {
            var mob = p.GetComp<MobRankComponent>();
            if (mob != null && mob.IsInitialized) return (int)mob.Rank;
            var ic = IsekaiComponent.GetCached(p);
            if (ic != null) return (int)ic.GetRank();
            return (int)MobRankTier.F;
        }

        /// <summary>
        /// Best available LEVEL for any pawn, for scaling the pressure weight. Humanlikes
        /// carry it on the Isekai component. Creatures track levels only while
        /// player-owned, so a wild or hostile creature with a rank but a default level 1
        /// falls back to a representative level for its rank band, mirroring the raid
        /// system's per-rank targets, so the weight scales sanely against beasts too.
        /// </summary>
        public static int GetPawnLevelInt(Pawn p)
        {
            var ic = IsekaiComponent.GetCached(p);
            if (ic != null) return Mathf.Max(1, ic.currentLevel);

            var mob = p.GetComp<MobRankComponent>();
            if (mob != null && mob.IsInitialized)
            {
                int bandLevel;
                switch (mob.Rank)
                {
                    case MobRankTier.E: bandLevel = 8; break;
                    case MobRankTier.D: bandLevel = 14; break;
                    case MobRankTier.C: bandLevel = 22; break;
                    case MobRankTier.B: bandLevel = 38; break;
                    case MobRankTier.A: bandLevel = 70; break;
                    case MobRankTier.S: bandLevel = 130; break;
                    case MobRankTier.SS: bandLevel = 280; break;
                    case MobRankTier.SSS: bandLevel = 450; break;
                    case MobRankTier.Nation: bandLevel = 800; break;
                    default: bandLevel = 3; break;
                }
                return Mathf.Max(mob.currentLevel, bandLevel);
            }
            return 1;
        }

        private static HediffDef _weightDef;
        public static HediffDef WeightDef =>
            _weightDef ?? (_weightDef = DefDatabase<HediffDef>.GetNamedSilentFail("Isekai_AuraPressureWeight"));

        /// <summary>
        /// The 1-2 rank version of the pressure: a consciousness weight whose severity is
        /// the LEVEL gap, so a near-peer barely feels it and a pawn half the caster's level
        /// staggers hard, exactly as asked. The stages cap at -38% consciousness, which
        /// cannot down a healthy pawn by itself (vanilla downs below 30%), so this path can
        /// never quietly become the stun it replaced. Refreshes like the stun: severity and
        /// remaining time only ever ratchet up within one fight, never down.
        /// </summary>
        private static bool ApplyWeight(IsekaiComponent casterComp, Pawn target, int stunTicks)
        {
            try
            {
                HediffDef def = WeightDef;
                if (def == null || target?.health == null) return false;

                int casterLevel = Mathf.Max(1, casterComp.currentLevel);
                int targetLevel = GetPawnLevelInt(target);
                float severity = Mathf.Clamp(1f - targetLevel / (float)casterLevel, 0.05f, 1f);
                int ticks = Mathf.Min(MaxDownTicks, stunTicks * WeightDurationFactor);

                Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(def);
                if (existing != null)
                {
                    existing.Severity = Mathf.Max(existing.Severity, severity);
                    var ec = existing.TryGetComp<HediffComp_Disappears>();
                    if (ec != null) ec.ticksToDisappear = Mathf.Max(ec.ticksToDisappear, ticks);
                    return true;
                }

                Hediff hediff = HediffMaker.MakeHediff(def, target);
                hediff.Severity = severity;
                var comp = hediff.TryGetComp<HediffComp_Disappears>();
                if (comp != null) comp.ticksToDisappear = ticks;
                target.health.AddHediff(hediff);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Adds (or refreshes) the pressure hediff with a per-cast duration. True if applied.
        ///
        /// The hediff no longer downs the target — it carries no capMods at all. The actual
        /// incapacitation is a vanilla stun refreshed by HediffComp_AuraPressureStun, because a
        /// genuinely Downed pawn is read as a casualty by raid AI, quests, rescue jobs and
        /// capture. The first stun chunk is applied here so the target locks up on the same tick
        /// as the impulse rather than waiting for the comp's first refresh.
        /// </summary>
        private static bool ApplyDown(Pawn target, int ticks)
        {
            HediffDef def = DownDef;
            if (def == null || target.health == null) return false;

            Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null)
            {
                var ec = existing.TryGetComp<HediffComp_Disappears>();
                if (ec != null) ec.ticksToDisappear = Mathf.Max(ec.ticksToDisappear, ticks);
                HediffComp_AuraPressureStun.ApplyStunFor(target, Mathf.Max(ec?.ticksToDisappear ?? ticks, ticks));
                return true;
            }

            Hediff hediff = HediffMaker.MakeHediff(def, target);
            var comp = hediff.TryGetComp<HediffComp_Disappears>();
            if (comp != null) comp.ticksToDisappear = ticks; // override the def default (set in CompPostMake)
            target.health.AddHediff(hediff);
            HediffComp_AuraPressureStun.ApplyStunFor(target, ticks);
            return true;
        }

        private static void PlayImpulseVfx(Pawn caster, float range)
        {
            Map map = caster.Map;
            Vector3 pos = caster.DrawPos;

            // ── Main event: rendered shockwave rings, ground flash, pressure column,
            // radial streaks and a camera shake, all scaled to the real impulse radius. ──
            Color auraColor = ResolveAuraColor(caster);
            Effects.AuraPressureFX.Trigger(map, pos, range, auraColor);

            // Vanilla flecks layered underneath for grit.
            FleckDef ripple = DefDatabase<FleckDef>.GetNamedSilentFail("PsycastAreaEffect");
            if (ripple != null)
                FleckMaker.Static(caster.Position, map, ripple, range * 1.2f);

            float dustR = Mathf.Clamp(range * 0.18f, 1.6f, 5f);
            for (int i = 0; i < 12; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i / 12f * 360f, 0f) * Vector3.forward;
                FleckMaker.ThrowDustPuffThick(pos + dir * dustR, map, 2.4f,
                    new Color(auraColor.r, auraColor.g, auraColor.b, 0.85f));
            }

            PlayImpulseSound(caster, map);
        }

        /// <summary>
        /// A single psychic tone — the sound of presence, not detonation. (An explosion layer
        /// was tried and removed: it read as a bomb going off rather than an aura.)
        /// Names resolve silently, so a missing DLC def just falls through to the next.
        /// PsychicPulseGlobal is a Core def (verified), so everyone hears the intended sound.
        /// </summary>
        private static void PlayImpulseSound(Pawn caster, Map map)
        {
            PlayFirst(new TargetInfo(caster.Position, map),
                "PsychicPulseGlobal",
                "Psycast_Skip_Entry",
                "Psycast_Skip_Exit");
        }

        private static void PlayFirst(TargetInfo where, params string[] defNames)
        {
            for (int i = 0; i < defNames.Length; i++)
            {
                SoundDef snd = DefDatabase<SoundDef>.GetNamedSilentFail(defNames[i]);
                if (snd != null)
                {
                    snd.PlayOneShot(where);
                    return;
                }
            }
        }
    }
}
