using System;
using RimWorld;
using UnityEngine;
using Verse;
using IsekaiLeveling.UI;
using System.Runtime.CompilerServices;

namespace IsekaiLeveling.MobRanking
{
    /// <summary>
    /// Component that stores and displays a mob's rank
    /// Attached to all non-player humanlike pawns (animals, insects, anomalies, etc.)
    /// Each individual creature gets a stable random variation within their species' rank range.
    /// Player-faction creatures also gain XP and level up using the same allocation system as colonists.
    /// </summary>
    public class MobRankComponent : ThingComp
    {
        // Cached rank data — derived ONCE per creature from its species' combat power
        // (MobRankCalculator.RankFor) and then persisted. See RecalculateRank + PostExposeData.
        private MobRankTier cachedRank = MobRankTier.F;
        private MobRankTier cachedBaseRank = MobRankTier.F;
        private bool cachedIsElite = false;
        private bool isInitialized = false;

        /// <summary>
        /// Which rank system produced <see cref="cachedRank"/>. 0 is the old random roll;
        /// 1 is the power-derived ladder. Saves written under 0 are re-derived once on load,
        /// otherwise a colony would keep its F-rank thrumbos forever.
        /// </summary>
        private int rankSystemVersion = 0;
        private const int CurrentRankSystemVersion = 1;

        /// <summary>
        /// This individual's luck: the rungs it landed above or below its species, in
        /// the -1..+1 range. Persisted, so a creature keeps the same rank for life.
        /// </summary>
        private int rankRollOffset = 0;

        /// <summary>True once this creature has rolled its variance, so it only ever
        /// rolls once even if the rank is derived again later.</summary>
        private bool rankRolled = false;

        /// <summary>
        /// The world-difficulty shift the cached rank was derived under. When the player
        /// moves the difficulty setting this no longer matches, and the rank is derived
        /// again on load; without it the setting would only affect creatures spawned
        /// afterwards, and an existing colony would see no change at all.
        /// </summary>
        private int rankDifficultyStamp = 0;

        /// <summary>Whether the cached rank came from the legacy dice roll, so flipping
        /// that setting re-derives on the next load just as a difficulty change does.</summary>
        private bool rankLegacyStamp = false;

        // ── Leveling state (player-faction creatures) ──────────────────────────
        public int currentLevel = 1;
        public int currentXP = 0;
        public IsekaiStatAllocation stats = new IsekaiStatAllocation();
        public bool statsInitialized = false;
        private int lastNotifiedLevel = 0;
        private int lastLoggedLevel = 0;

        // ── Rank override (for quest-spawned bosses / forced-rank targets) ─────
        // When set, RecalculateRank skips threat-score logic and uses these values.
        private bool hasRankOverride = false;
        private MobRankTier overriddenRank = MobRankTier.F;
        private bool overriddenElite = false;

        /// <summary>
        /// True once RecalculateRank has populated the cached rank/stats at least once.
        /// Read-only view of the private flag for external callers (StatWorkers, UI, patches).
        /// </summary>
        public bool IsInitialized => isInitialized;

        public MobRankTier Rank
        {
            // Harmony-patched by Isekai Creatures (RankClimbPatch). Never inlined, so the patch always runs:
            // RimWorld 1.7's runtime only guarantees that for the game's own methods.
            [MethodImpl(MethodImplOptions.NoInlining)]
            get
            {
                EnsureInitialized();
                return cachedRank;
            }
        }
        
        public MobRankTier BaseRank
        {
            get
            {
                EnsureInitialized();
                return cachedBaseRank;
            }
        }

        /// <summary>
        /// Returns true if this creature is elite (separate from rank, 10% chance for C+ ranks)
        /// Elite creatures get bonus stats on top of their rank bonuses
        /// </summary>
        public bool IsElite
        {
            get
            {
                EnsureInitialized();
                return cachedIsElite;
            }
        }
        
        /// <summary>
        /// How many tiers above base this creature rolled
        /// </summary>
        public int RankBonus => (int)Rank - (int)BaseRank;

        public string RankString => MobRankUtility.GetRankString(Rank);
        public Color RankColor => MobRankUtility.GetRankColor(Rank);
        public string RankTitle => MobRankUtility.GetRankTitle(Rank);

        public Pawn Pawn => parent as Pawn;

        /// <summary>
        /// Triggers the one-time rank roll if this creature hasn't been initialized yet.
        /// After the first call (or after a save load), this is a no-op.
        /// </summary>
        private void EnsureInitialized()
        {
            if (isInitialized) return;
            RecalculateRank();
        }

        /// <summary>
        /// Random-roll-per-creature: each non-overridden creature picks its rank ONCE
        /// from PawnStatGenerator.RollStandardRank(), then derives stats from that rank.
        /// Subsequent calls are no-ops because <see cref="statsInitialized"/> latches to true.
        /// World bosses with <see cref="hasRankOverride"/> bypass the roll entirely.
        /// </summary>
        public void RecalculateRank()
        {
            if (Pawn == null) return;

            // Honor mod-settings opt-outs. Quest-spawned bosses with hasRankOverride
            // bypass the exclude check on purpose — the player explicitly summoned them.
            if (!hasRankOverride && MobRankInjector.IsExcludedFromRanking(Pawn))
            {
                // Mark "evaluated" so we don't re-enter every stat query, but leave
                // cachedRank/stats at their defaults so this creature contributes
                // nothing to the leveling system. Re-enabling the setting later will
                // start fresh on the next load (statsInitialized stays false).
                isInitialized = true;
                return;
            }

            MobRankStatPatches.SetCalculatingRank(true);
            try
            {
                if (hasRankOverride)
                {
                    cachedRank = overriddenRank;
                    cachedBaseRank = overriddenRank;
                    cachedIsElite = overriddenElite;
                    EnsureStatsInitialized();
                }
                else if (!statsInitialized)
                {
                    // The SPECIES rung comes from what the creature is, not from a roll:
                    // every thrumbo starts from SS, every chicken from F. See
                    // MobRankCalculator, which also applies the difficulty shift.
                    cachedBaseRank = MobRankCalculator.RankFor(Pawn);

                    // Then this INDIVIDUAL's luck, one rung at most either way. The
                    // species still decides what you are looking at, so a thrumbo is
                    // never a chicken, but two thrumbos need not be identical and the
                    // ladder stops feeling like a lookup table.
                    //
                    // Rolled ONCE in the creature's life and kept thereafter, which is
                    // why the roll is guarded rather than just assigned: a difficulty
                    // change re-derives the species rung underneath it, and rerolling
                    // here would also quietly reshuffle every animal's luck.
                    if (!rankRolled)
                    {
                        rankRollOffset = IsekaiLevelingSettings.UseLegacyCreatureRanking
                            ? 0
                            : RollRankVariance();
                        rankRolled = true;
                    }
                    cachedRank = MobRankUtility.ShiftTier(cachedBaseRank, rankRollOffset);
                    rankDifficultyStamp = MobRankUtility.DifficultyShift;
                    rankLegacyStamp = IsekaiLevelingSettings.UseLegacyCreatureRanking;
                    cachedIsElite = false;

                    // Elite is the ONLY randomness left, and it is deliberately kept: it
                    // produces the rare named standout ("Bonecrusher the Bear") without
                    // making the species rank itself unpredictable.
                    float eliteChance = GetEliteChance(cachedRank);
                    if (eliteChance > 0f && Rand.Chance(eliteChance))
                    {
                        cachedIsElite = true;
                        EnsureEliteName();
                    }

                    EnsureStatsInitialized(MobRankUtility.GetRankString(cachedRank));
                }
                // else: rank already loaded from save; nothing to (re-)compute.

                isInitialized = true;
            }
            finally
            {
                MobRankStatPatches.SetCalculatingRank(false);
            }
        }

        /// <summary>
        /// One rung of individual variation, or none.
        ///
        /// WEIGHTED TOWARD ZERO on purpose. At 20/60/20 most creatures still sit exactly
        /// where their species says, so the ladder keeps meaning something and a player
        /// can still judge a fight on sight; the minority that drift give the world the
        /// texture that a pure lookup was missing. A flat third each would make the
        /// species rung barely more likely than the two beside it, which is most of the
        /// way back to the dice roll this system replaced.
        ///
        /// Capped at one rung so a variance roll can never turn a C into an S. The
        /// difficulty setting is the knob for moving the whole world; this is only ever
        /// the individual.
        /// </summary>
        private static int RollRankVariance()
        {
            float roll = Rand.Value;
            if (roll < 0.20f) return -1;
            if (roll < 0.80f) return 0;
            return 1;
        }

        /// <summary>
        /// Per-rank elite probability table. Mirrors the originally shipped distribution:
        /// commoner ranks have a higher elite chance than the rare top tiers, since the
        /// top-tier creatures are already rare and don't need to compound their rarity.
        /// </summary>
        private static float GetEliteChance(MobRankTier rank)
        {
            switch (rank)
            {
                case MobRankTier.C:      return 0.05f;
                case MobRankTier.B:      return 0.06f;
                case MobRankTier.A:      return 0.07f;
                case MobRankTier.S:      return 0.05f;
                case MobRankTier.SS:     return 0.04f;
                case MobRankTier.SSS:    return 0.03f;
                case MobRankTier.Nation: return 0.03f;
                default:                 return 0f;
            }
        }

        /// <summary>
        /// Generates the per-creature stat allocation and starting level the first
        /// time we know this creature's rank. Used by Window_CreatureStats and GainXP.
        /// </summary>
        /// <param name="rankStringOverride">Pass the rank string already produced by
        /// the roller to skip redundant enum→string conversion; otherwise derived from
        /// <see cref="cachedRank"/>.</param>
        private void EnsureStatsInitialized(string rankStringOverride = null)
        {
            if (statsInitialized) return;
            if (stats == null) stats = new IsekaiStatAllocation();

            string rankString = rankStringOverride ?? MobRankUtility.GetRankString(cachedRank);
            try
            {
                PawnStatGenerator.GenerateStatsForRank(rankString, stats);
                currentLevel = PawnStatGenerator.CalculateLevelFromStats(stats);
                int minLevel = PawnStatGenerator.GetMinLevelForRank(rankString);
                if (currentLevel < minLevel) currentLevel = minLevel;
                stats.availableStatPoints = 0;
            }
            catch (Exception ex)
            {
                if (Prefs.DevMode)
                    Log.Warning($"[Isekai] EnsureStatsInitialized failed for {Pawn?.LabelShort}: {ex.Message}");
                currentLevel = 1;
            }
            statsInitialized = true;
        }

        /// <summary>
        /// Force this creature to a specific rank (used by world boss / quest bosses).
        /// Persists across saves and re-rolls of the threat-score path.
        /// </summary>
        public void SetRankOverride(MobRankTier forcedRank)
        {
            hasRankOverride = true;
            overriddenRank = forcedRank;
            cachedRank = forcedRank;
            cachedBaseRank = forcedRank;

            // Regenerate stats/level so the boss isn't trapped at level 1.
            statsInitialized = false;
            EnsureStatsInitialized();
            isInitialized = true;
        }

        /// <summary>
        /// Force the elite flag on/off; persists alongside SetRankOverride.
        /// </summary>
        public void SetEliteOverride(bool isElite)
        {
            cachedIsElite = isElite;
            overriddenElite = isElite;
            if (isElite) EnsureEliteName();
        }

        /// <summary>
        /// Gives the creature a flavorful elite name, but only for non-colonist
        /// faction creatures that don't already have a custom name.
        /// </summary>
        private void EnsureEliteName()
        {
            Pawn p = Pawn;
            if (p == null || p.RaceProps == null || p.RaceProps.Humanlike) return;
            if (p.Faction != null && p.Faction == Faction.OfPlayer) return;

            // Don't overwrite a name the player has already set
            if (p.Name is NameSingle ns)
            {
                string kindLabel = p.kindDef?.LabelCap ?? p.def?.LabelCap;
                if (!string.IsNullOrWhiteSpace(ns.Name) && ns.Name != kindLabel) return;
            }
            else if (p.Name != null)
            {
                // Pawn has a triple/composite name (rare for animals) — leave it alone
                return;
            }

            p.Name = new NameSingle(MobRankUtility.GenerateEliteName(p, cachedRank), false);
        }

        /// <summary>
        /// Force a fresh rank roll (e.g. dev-mode reroll button). Wipes both the
        /// initialization and the stat seed so RecalculateRank rolls anew.
        /// </summary>
        public void ForceRecalculate()
        {
            isInitialized = false;
            statsInitialized = false;
            RecalculateRank();
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            RecalculateRank();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();

            // Random-rolled rank, overrides, and per-creature XP/stats all persist.
            // Without these, every load would reroll the rank to a different tier.
            Scribe_Values.Look(ref hasRankOverride, "hasRankOverride", false);
            Scribe_Values.Look(ref overriddenRank, "overriddenRank", MobRankTier.F);
            Scribe_Values.Look(ref overriddenElite, "overriddenElite", false);
            Scribe_Values.Look(ref cachedRank, "mobRank", MobRankTier.F);
            Scribe_Values.Look(ref cachedBaseRank, "mobBaseRank", MobRankTier.F);
            Scribe_Values.Look(ref cachedIsElite, "mobIsElite", false);
            Scribe_Values.Look(ref currentLevel, "mobLevel", 1);
            Scribe_Values.Look(ref currentXP, "mobXP", 0);
            Scribe_Values.Look(ref statsInitialized, "mobStatsInit", false);
            Scribe_Values.Look(ref rankSystemVersion, "mobRankSystemVersion", 0);
            Scribe_Values.Look(ref rankRollOffset, "mobRankRoll", 0);
            Scribe_Values.Look(ref rankRolled, "mobRankRolled", false);
            Scribe_Values.Look(ref rankDifficultyStamp, "mobRankDifficulty", 0);
            Scribe_Values.Look(ref rankLegacyStamp, "mobRankLegacy", false);
            Scribe_Deep.Look(ref stats, "mobStats");

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (stats == null) stats = new IsekaiStatAllocation();
                if (hasRankOverride)
                {
                    // Override re-applies on every load so a hot-swapped boss def can't drift.
                    cachedRank = overriddenRank;
                    cachedBaseRank = overriddenRank;
                    cachedIsElite = overriddenElite;
                }
                if (statsInitialized)
                {
                    // Rank already derived; skip re-deriving next time RecalculateRank fires.
                    isInitialized = true;
                }

                MigrateRankSystem();
                ReDeriveIfDifficultyChanged();
            }
        }

        /// <summary>
        /// Re-derives the rank when the player has moved the world-difficulty setting
        /// since this creature was last saved.
        ///
        /// Without this the setting would be nearly invisible: it would apply only to
        /// creatures spawned afterwards, so an established colony would keep a map full
        /// of animals ranked under the old difficulty and the player would reasonably
        /// conclude the option did nothing.
        ///
        /// The guards match <see cref="MigrateRankSystem"/> for the same reasons. A boss
        /// with an explicit override was ranked deliberately. A creature with XP on the
        /// clock owns its rank, because its level and spent stat points hang off it, and
        /// rebuilding a pet the player has grown for a hundred hours to satisfy a
        /// settings change would destroy real progression.
        ///
        /// The individual's variance roll survives, since <see cref="rankRolled"/> stays
        /// true: the world moves, one creature's luck does not.
        /// </summary>
        private void ReDeriveIfDifficultyChanged()
        {
            bool legacyNow = IsekaiLevelingSettings.UseLegacyCreatureRanking;
            if (rankDifficultyStamp == MobRankUtility.DifficultyShift
                && rankLegacyStamp == legacyNow) return;

            // Switching ranking systems invalidates the individual's luck too: the
            // legacy roll carries its own spread, so a stored variance offset from the
            // ladder must not ride along on top of it, or back onto it afterwards.
            if (rankLegacyStamp != legacyNow) rankRolled = false;
            if (hasRankOverride) return;
            if (currentXP > 0) return;

            statsInitialized = false;
            isInitialized = false;
        }

        /// <summary>
        /// Moves a creature saved under the old random-roll system onto the power-derived
        /// ladder, once, on load.
        ///
        /// WHY THE currentXP GUARD. Wild creatures never earn XP, so re-deriving them costs
        /// nothing and is the whole point — a save full of F-rank thrumbos should fix itself.
        /// But a player-faction creature that HAS earned XP owns its rank: it climbed there
        /// by levelling, and its level, stats and spent points all hang off that. Rebuilding
        /// it from species power would delete real progression on a pet the player has been
        /// growing for a hundred hours, so anything with XP on the clock is left exactly as
        /// it is. A tamed animal that never fought has no XP and is re-derived like any other.
        ///
        /// Bosses with an explicit rank override are never touched: their rank was chosen.
        /// </summary>
        private void MigrateRankSystem()
        {
            if (rankSystemVersion >= CurrentRankSystemVersion) return;
            rankSystemVersion = CurrentRankSystemVersion;

            if (hasRankOverride) return;
            if (currentXP > 0) return;

            // Clearing both flags sends the next Rank access back through RecalculateRank,
            // which re-derives the rank and regenerates the stat block and level to match.
            statsInitialized = false;
            isInitialized = false;
        }

        // ── Leveling API ──────────────────────────────────────────────────────

        /// <summary>
        /// XP threshold for the next level. Curve mirrors the colonist leveling system.
        /// </summary>
        public int XPToNextLevel
        {
            get
            {
                const float baseXP = 100f;
                const float exponent = 1.5f;
                return Mathf.Max(100, Mathf.RoundToInt(baseXP * Mathf.Pow(currentLevel, exponent)));
            }
        }

        public float LevelProgress => (float)currentXP / Mathf.Max(1, XPToNextLevel);

        /// <summary>
        /// Award XP to this creature. Only player-faction (and optionally mech) creatures level up.
        /// Wisdom multiplies XP gained, mirroring the colonist progression.
        /// </summary>
        public void GainXP(int amount, string source = null)
        {
            Pawn p = Pawn;
            if (p?.Faction == null || !p.Faction.IsPlayer) return;
            if (p.RaceProps.IsMechanoid && !(IsekaiMod.Settings?.EnableMechCreatureXP ?? true)) return;
            // Excluded creature types don't level up — no XP, no notifications, no FX.
            if (MobRankInjector.IsExcludedFromRanking(p)) return;

            int maxLevel = IsekaiMod.Settings?.MaxLevel ?? 1600;
            if (currentLevel >= maxLevel) return;

            float xpMult = IsekaiMod.Settings?.XPMultiplier ?? 3f;
            int gained = Mathf.RoundToInt(amount * xpMult);

            if (statsInitialized && stats != null && stats.wisdom > 0f)
            {
                gained = Mathf.RoundToInt(gained * (1f + stats.wisdom * 0.02f));
            }

            if (amount > 0 && gained <= 0) gained = 1;
            currentXP += gained;

            bool notify = IsekaiMod.Settings?.EnableXPNotifications ?? true;
            if (notify && p.Spawned)
            {
                if (gained >= 15) IsekaiAnimations.PlayXPGainEffect(p, gained, source);
                else if (gained >= 5) IsekaiAnimations.PlaySmallXPEffect(p, gained);
            }

            // Cap recursion in case of degenerate XP awards
            int safety = 0;
            while (currentXP >= XPToNextLevel && currentLevel < maxLevel && safety < 50)
            {
                LevelUp();
                safety++;
            }
        }

        /// <summary>
        /// Drain any banked XP that's already past the next level threshold.
        /// Called from CompTickRare so deferred XP from offline awards still levels up.
        /// </summary>
        public void ProcessDeferredLevelUps()
        {
            int maxLevel = IsekaiMod.Settings?.MaxLevel ?? 1600;
            int safety = 0;
            while (currentXP >= XPToNextLevel && currentLevel < maxLevel && safety < 50)
            {
                LevelUp();
                safety++;
            }
        }

        private void LevelUp()
        {
            string oldRank = GetRankFromLevel();
            currentXP -= XPToNextLevel;
            currentLevel++;
            stats?.OnLevelUp();

            string newRank = GetRankFromLevel();
            if (oldRank != newRank && !hasRankOverride)
            {
                // Promote the cached rank only when the player earned it.
                // Bosses with overrides keep their forced rank.
                cachedRank = RankTierFromString(newRank);
            }

            Pawn p = Pawn;
            bool announce = IsekaiMod.Settings != null
                && IsekaiMod.Settings.EnableLevelUpNotifications
                && (currentLevel <= 10 || currentLevel % 10 == 0 || currentLevel - lastNotifiedLevel >= 10);
            if (announce && p != null)
            {
                lastNotifiedLevel = currentLevel;
                string title = p.LabelShort + " Leveled Up!";
                string body = $"{p.LabelShort} has reached level {currentLevel}!\n\nThey have {stats?.availableStatPoints ?? 0} stat point(s) to spend.";
                if (IsekaiMod.Settings.UseLevelUpNotice)
                    Messages.Message($"{title} (Lv{currentLevel})", p, MessageTypeDefOf.PositiveEvent, false);
                else
                    Find.LetterStack.ReceiveLetter(title, body, LetterDefOf.PositiveEvent, p);
            }

            if (p != null && p.Spawned && (currentLevel <= 10 || currentLevel % 5 == 0))
            {
                IsekaiAnimations.PlayLevelUpEffect(p, currentLevel);
            }

            if (currentLevel <= 10 || currentLevel % 25 == 0 || currentLevel - lastLoggedLevel >= 25)
            {
                lastLoggedLevel = currentLevel;
                Log.Message($"[Isekai Leveling] {p?.LabelShort} (creature) reached level {currentLevel}");
            }
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            Pawn p = Pawn;
            int maxLevel = IsekaiMod.Settings?.MaxLevel ?? 1600;
            if (p != null && !p.Dead && !p.Destroyed
                && p.Faction != null && p.Faction.IsPlayer
                && currentXP >= XPToNextLevel && currentLevel < maxLevel)
            {
                ProcessDeferredLevelUps();
            }
        }

        /// <summary>
        /// Maps the current level to a rank string (used by Window_CreatureStats).
        /// Mirrors the colonist progression breakpoints.
        /// </summary>
        public string GetRankFromLevel()
        {
            return IsekaiLeveling.MobRanking.MobRankUtility.RankStringFromLevel(currentLevel);
        }

        public static MobRankTier RankTierFromString(string rank)
        {
            switch (rank)
            {
                case "Nation": return MobRankTier.Nation;
                case "SSS": return MobRankTier.SSS;
                case "SS": return MobRankTier.SS;
                case "S": return MobRankTier.S;
                case "A": return MobRankTier.A;
                case "B": return MobRankTier.B;
                case "C": return MobRankTier.C;
                case "D": return MobRankTier.D;
                case "E": return MobRankTier.E;
                default: return MobRankTier.F;
            }
        }

        /// <summary>
        /// The rank line under a creature's name.
        ///
        /// DELIBERATELY NO STAT NUMBERS. This used to print a second line reading
        /// "HP: +60% | DMG: +40% | SPD: +15% | ARM: +10%", which turned every wolf into a
        /// spreadsheet row and broke the illusion the rank exists to create. A rank is meant
        /// to read as what a creature IS — a grizzly is an A-rank beast — not as a list of
        /// modifiers applied to it. The multipliers still do exactly what they did; they are
        /// simply no longer narrated at the player.
        /// </summary>
        public override string CompInspectStringExtra()
        {
            if (!IsekaiLevelingSettings.showMobRanks) return null;
            if (!MobRankInjector.ShouldShowMobRank(Pawn)) return null;

            string eliteMarker = IsElite ? " ★" : "";
            string eliteLabel = IsElite ? " (Elite)" : "";

            return $"Rank: {RankString}{eliteMarker} - {RankTitle}{eliteLabel}";
        }
    }

    /// <summary>
    /// Component properties for XML definition
    /// </summary>
    public class CompProperties_MobRank : CompProperties
    {
        public CompProperties_MobRank()
        {
            compClass = typeof(MobRankComponent);
        }
    }
}
