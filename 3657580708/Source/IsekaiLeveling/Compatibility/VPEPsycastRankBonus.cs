using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using IsekaiLeveling.MobRanking;

namespace IsekaiLeveling.Compatibility
{
    /// <summary>
    /// A second, additive psycast roll for high ranked NPCs, layered on top of Vanilla
    /// Psycasts Expanded rather than replacing anything it does.
    ///
    /// HOW VPE ALREADY DOES IT. VPE postfixes <c>PawnGenerator.GenerateNewPawnInternal</c>
    /// and reads a <c>PawnKindAbilityExtension_Psycasts</c> mod extension off the pawn's
    /// KIND. That extension is what decides whether a pawn is a psycaster at all, which
    /// paths it unlocks, how many abilities it rolls and how many stat upgrade points it
    /// gets. A kind with no extension never produces a psycaster.
    ///
    /// That roll is deliberately left alone. This runs later, on spawn, and only ever
    /// ADDS: it never edits, removes or re-rolls what VPE decided. A pawn VPE already
    /// made into a psycaster keeps every path and ability it was given and simply gains
    /// more on top.
    ///
    /// WHY IT IS NOT A GENERATION PATCH. Rank comes from <c>IsekaiComponent.currentLevel</c>,
    /// and not every system sets that during generation. The Guild addon builds its roster
    /// with <c>PawnGenerator.GeneratePawn</c> and only then pins levels (Arthur is pinned to
    /// an authored level afterwards), and NationRankSystem promotes leaders later still. A
    /// postfix on generation would read the rolled level and miss all of it, so this hangs
    /// off spawn instead and re-checks whenever the pawn has climbed since last time.
    ///
    /// IDEMPOTENCE. The tier the bonus was last rolled at is stored on the component, so a
    /// pawn that spawns, leaves and returns is not boosted twice. Storing the TIER rather
    /// than a bool is what lets a pawn promoted from A to Nation get the difference later
    /// without also re-granting what it already has.
    ///
    /// EVERYTHING HERE IS REFLECTION. IsekaiLeveling does not reference VPE or VEF, and
    /// must load and run with neither installed. A single failed lookup disables the whole
    /// feature rather than throwing per pawn.
    /// </summary>
    public static class VPEPsycastRankBonus
    {
        private static bool resolved;
        private static bool available;

        // VPE / VEF types
        private static Type tPsycastHediff;      // VanillaPsycastsExpanded.Hediff_PsycastAbilities
        private static Type tPathDef;            // VanillaPsycastsExpanded.PsycasterPathDef
        private static Type tCompAbilities;      // VEF.Abilities.CompAbilities

        private static HediffDef implantDef;     // VPE_PsycastAbilityImplant

        private static FieldInfo fPoints;            // int points
        private static FieldInfo fUnlockedPaths;     // List<PsycasterPathDef>
        private static FieldInfo fPsylink;           // Hediff_Psylink psylink
        private static FieldInfo fAbilityLevels;     // AbilityDef[][] abilityLevelsInOrder
        private static FieldInfo fBlankAbility;      // static AbilityDef Blank

        private static MethodInfo mChangeLevel;      // ChangeLevel(int, bool)
        private static MethodInfo mImproveStats;     // ImproveStats(int)
        private static MethodInfo mUnlockPath;       // UnlockPath(PsycasterPathDef)
        private static MethodInfo mInitFromPsylink;  // InitializeFromPsylink(Hediff_Psylink)
        private static MethodInfo mCanPawnUnlock;    // CanPawnUnlock(Pawn)
        private static MethodInfo mGiveAbility;      // GiveAbility(AbilityDef)

        private static PropertyInfo pAllPathDefs;    // DefDatabase<PsycasterPathDef>.AllDefsListForReading

        /// <summary>VPE's own ceiling. Its settings default to 30; ChangeLevel does NOT clamp.</summary>
        private const int FallbackMaxPsycastLevel = 30;

        /// <summary>
        /// Per rank: chance the bonus fires, the level swing it grants, and how many extra
        /// paths to open so there is something to spend points on. Aggressive by choice:
        /// from SS upward most survivors are real casters rather than a rare flourish.
        /// </summary>
        private struct RankBonus
        {
            public float chance;
            public int minLevels, maxLevels;
            public int paths;
            public RankBonus(float c, int lo, int hi, int p) { chance = c; minLevels = lo; maxLevels = hi; paths = p; }
        }

        private static RankBonus BonusFor(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.B:      return new RankBonus(0.35f,  2,  5, 1);
                case MobRankTier.A:      return new RankBonus(0.55f,  4,  9, 1);
                case MobRankTier.S:      return new RankBonus(0.70f,  8, 14, 2);
                case MobRankTier.SS:     return new RankBonus(0.85f, 13, 20, 2);
                case MobRankTier.SSS:    return new RankBonus(0.95f, 18, 26, 3);
                case MobRankTier.Nation: return new RankBonus(1.00f, 22, 30, 3);
                default:                 return new RankBonus(0f, 0, 0, 0);
            }
        }

        /// <summary>Below this nothing is touched at all, per design.</summary>
        private const MobRankTier MinimumTier = MobRankTier.B;

        // ------------------------------------------------------------------ resolve

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            available = false;

            try
            {
                if (!ModCompatibility.VanillaPsycastsExpandedActive) return;

                tPsycastHediff = AccessTools.TypeByName("VanillaPsycastsExpanded.Hediff_PsycastAbilities");
                tPathDef = AccessTools.TypeByName("VanillaPsycastsExpanded.PsycasterPathDef");
                // VEF renamed its root namespace; accept either.
                tCompAbilities = AccessTools.TypeByName("VEF.Abilities.CompAbilities")
                              ?? AccessTools.TypeByName("VFECore.Abilities.CompAbilities");
                if (tPsycastHediff == null || tPathDef == null || tCompAbilities == null) return;

                implantDef = DefDatabase<HediffDef>.GetNamedSilentFail("VPE_PsycastAbilityImplant");
                if (implantDef == null) return;

                fPoints = AccessTools.Field(tPsycastHediff, "points");
                fUnlockedPaths = AccessTools.Field(tPsycastHediff, "unlockedPaths");
                fPsylink = AccessTools.Field(tPsycastHediff, "psylink");
                fAbilityLevels = AccessTools.Field(tPathDef, "abilityLevelsInOrder");
                fBlankAbility = AccessTools.Field(tPathDef, "Blank");

                // ChangeLevel is overloaded: (int) and (int, bool). Take the two-arg form so
                // the "gained a psylink" letter can be suppressed for NPCs.
                mChangeLevel = AccessTools.Method(tPsycastHediff, "ChangeLevel", new[] { typeof(int), typeof(bool) });
                mImproveStats = AccessTools.Method(tPsycastHediff, "ImproveStats", new[] { typeof(int) });
                mUnlockPath = AccessTools.Method(tPsycastHediff, "UnlockPath", new[] { tPathDef });
                mInitFromPsylink = AccessTools.Method(tPsycastHediff, "InitializeFromPsylink", new[] { typeof(Hediff_Psylink) });
                mCanPawnUnlock = AccessTools.Method(tPathDef, "CanPawnUnlock", new[] { typeof(Pawn) });
                mGiveAbility = AccessTools.Method(tCompAbilities, "GiveAbility");

                Type dbType = typeof(DefDatabase<>).MakeGenericType(tPathDef);
                pAllPathDefs = dbType.GetProperty("AllDefsListForReading", BindingFlags.Public | BindingFlags.Static);

                if (fPoints == null || fUnlockedPaths == null || fPsylink == null ||
                    fAbilityLevels == null || mChangeLevel == null || mImproveStats == null ||
                    mUnlockPath == null || mInitFromPsylink == null || mCanPawnUnlock == null ||
                    mGiveAbility == null || pAllPathDefs == null)
                {
                    Log.Warning("[Isekai Leveling] VPE psycast rank bonus disabled: VPE's API did not match what was expected.");
                    return;
                }

                available = true;
                Log.Message("[Isekai Leveling] VPE psycast rank bonus ready (B rank and above).");
            }
            catch (Exception ex)
            {
                available = false;
                Log.Warning($"[Isekai Leveling] VPE psycast rank bonus disabled: {ex.Message}");
            }
        }

        // ------------------------------------------------------------------ entry

        /// <summary>
        /// Roll and apply the bonus if this pawn has climbed into a tier it has not been
        /// rolled for yet. Safe to call on every spawn: it is a no-op after the first
        /// success at a given tier, and cheap to reject.
        /// </summary>
        public static void TryApply(Pawn pawn, IsekaiComponent comp)
        {
            try
            {
                if (pawn == null || comp == null || pawn.Dead || pawn.Destroyed) return;
                if (pawn.RaceProps == null || !pawn.RaceProps.Humanlike) return;

                // NPCs only. The player's own colonists level through play and spend their
                // own points; handing them free psycasts would bypass that entirely.
                if (pawn.Faction != null && pawn.Faction.IsPlayer) return;

                if (!IsekaiLevelingSettings.VPEPsycastRankBonusEnabled) return;

                // Authored characters opt into psycasts explicitly (spec.rollPsycastBonus /
                // TryApplyForced); the automatic roll keeps its hands off them like every
                // other generator.
                if (comp.forgeLocked) return;

                MobRankTier tier = MobRankUtility.TierFromLevel(comp.currentLevel);
                if (tier < MinimumTier) return;

                // Already rolled at this tier or higher. A promoted pawn re-rolls at the
                // new tier and gets the difference, never the whole amount again.
                if (comp.psycastBonusTier >= (int)tier) return;

                Resolve();
                if (!available) return;

                comp.psycastBonusTier = (int)tier;

                RankBonus bonus = BonusFor(tier);
                if (bonus.chance <= 0f || !Rand.Chance(bonus.chance)) return;

                Apply(pawn, bonus);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Psycast rank bonus failed for {pawn?.LabelShortCap}: {ex.Message}");
            }
        }

        /// <summary>
        /// The roll for AUTHORED characters: same tier gates, same per-tier chances, same
        /// idempotence via psycastBonusTier — but it ignores the forge lock (the caller IS
        /// the author), the player-faction check and the mod setting. Used by the Character
        /// Forge (spec.rollPsycastBonus) and the title duel rival, whose lock now suppresses
        /// the automatic spawn-time roll along with everything else.
        /// </summary>
        public static void TryApplyForced(Pawn pawn, IsekaiComponent comp)
        {
            try
            {
                if (pawn == null || comp == null || pawn.Dead || pawn.Destroyed) return;
                if (pawn.RaceProps == null || !pawn.RaceProps.Humanlike) return;
                if (!ModCompatibility.VanillaPsycastsExpandedActive) return;

                MobRankTier tier = MobRankUtility.TierFromLevel(comp.currentLevel);
                if (tier < MinimumTier) return;
                if (comp.psycastBonusTier >= (int)tier) return;

                Resolve();
                if (!available) return;

                comp.psycastBonusTier = (int)tier;

                RankBonus bonus = BonusFor(tier);
                if (bonus.chance <= 0f || !Rand.Chance(bonus.chance)) return;

                Apply(pawn, bonus);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Forced psycast bonus failed for {pawn?.LabelShortCap}: {ex.Message}");
            }
        }

        // ------------------------------------------------------------------ apply

        private static void Apply(Pawn pawn, RankBonus bonus)
        {
            object hediff = GetOrCreatePsycastHediff(pawn);
            if (hediff == null) return;

            object comp = GetAbilitiesComp(pawn);
            if (comp == null) return;

            var levelHediff = hediff as Hediff_Level;
            if (levelHediff == null) return;

            int maxLevel = MaxPsycastLevel();
            int wanted = Rand.RangeInclusive(bonus.minLevels, bonus.maxLevels);
            int granted = Mathf.Clamp(maxLevel - levelHediff.level, 0, wanted);

            if (granted > 0)
            {
                // Two-arg overload, sendLetter false. It routes through VPE's own override,
                // so points are credited and the vanilla psylink level is kept in sync.
                mChangeLevel.Invoke(hediff, new object[] { granted, false });
            }

            OpenPaths(pawn, hediff, bonus.paths);

            // Points are what VPE spends on abilities and stat upgrades. Whatever the pawn
            // is holding now (its own plus what the levels just credited) gets spent, so it
            // does not sit on an unused pile the way an un-played NPC otherwise would.
            int points = fPoints.GetValue(hediff) is int p ? p : 0;
            if (points <= 0) return;

            int forAbilities = Mathf.Max(1, Mathf.RoundToInt(points * 0.6f));
            int spent = GrantAbilities(pawn, hediff, comp, forAbilities);

            int remaining = Mathf.Max(0, points - spent);
            if (remaining > 0)
            {
                mImproveStats.Invoke(hediff, new object[] { remaining });
                fPoints.SetValue(hediff, Mathf.Max(0, points - spent - remaining));
            }
        }

        /// <summary>VPE's configurable ceiling; ChangeLevel does not enforce it, so we must.</summary>
        private static int MaxPsycastLevel()
        {
            try
            {
                Type modType = AccessTools.TypeByName("VanillaPsycastsExpanded.PsycastsMod");
                FieldInfo settingsField = modType != null ? AccessTools.Field(modType, "Settings") : null;
                object settings = settingsField?.GetValue(null);
                FieldInfo maxField = settings != null ? AccessTools.Field(settings.GetType(), "maxLevel") : null;
                if (maxField?.GetValue(settings) is int max && max > 0) return max;
            }
            catch { }
            return FallbackMaxPsycastLevel;
        }

        /// <summary>
        /// Mirrors VPE's own generation order: psylink first, then the implant, then link
        /// the two. Doing it in any other order leaves the implant without a psylink and
        /// its level reads as zero.
        /// </summary>
        private static object GetOrCreatePsycastHediff(Pawn pawn)
        {
            if (pawn.health?.hediffSet == null) return null;

            // Both hediffs sit on the brain. A race without one cannot carry a psylink at
            // all, and adding a brain hediff with a null part leaves it unattached and
            // misbehaving later, so bail rather than half-create a psycaster.
            BodyPartRecord brain = pawn.health.hediffSet.GetBrain();
            if (brain == null) return null;

            var psylink = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.PsychicAmplifier) as Hediff_Psylink;
            if (psylink == null)
            {
                psylink = HediffMaker.MakeHediff(HediffDefOf.PsychicAmplifier, pawn, brain) as Hediff_Psylink;
                if (psylink == null) return null;
                pawn.health.AddHediff(psylink, brain);
            }

            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(implantDef);
            if (existing == null)
            {
                existing = HediffMaker.MakeHediff(implantDef, pawn, brain);
                if (existing == null) return null;
                pawn.health.AddHediff(existing, brain);
            }

            if (!tPsycastHediff.IsInstanceOfType(existing)) return null;

            if (fPsylink.GetValue(existing) == null)
                mInitFromPsylink.Invoke(existing, new object[] { psylink });

            return existing;
        }

        private static object GetAbilitiesComp(Pawn pawn)
        {
            List<ThingComp> comps = pawn.AllComps;
            if (comps == null) return null;
            for (int i = 0; i < comps.Count; i++)
                if (tCompAbilities.IsInstanceOfType(comps[i])) return comps[i];
            return null;
        }

        private static void OpenPaths(Pawn pawn, object hediff, int count)
        {
            if (count <= 0) return;

            var already = fUnlockedPaths.GetValue(hediff) as IList;
            var all = pAllPathDefs.GetValue(null) as IList;
            if (all == null) return;

            var candidates = new List<object>();
            for (int i = 0; i < all.Count; i++)
            {
                object path = all[i];
                if (path == null) continue;
                if (already != null && already.Contains(path)) continue;
                try
                {
                    if (mCanPawnUnlock.Invoke(path, new object[] { pawn }) is bool ok && ok)
                        candidates.Add(path);
                }
                catch { }
            }

            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int pick = Rand.Range(0, candidates.Count);
                mUnlockPath.Invoke(hediff, new[] { candidates[pick] });
                candidates.RemoveAt(pick);
            }
        }

        /// <summary>
        /// Grants abilities walking each unlocked path from its first tier upward.
        /// Tree order is what satisfies prerequisites: taking a tier-3 ability without its
        /// tier-2 parent leaves a caster VPE's own UI considers malformed, and going in
        /// order means the prereq check never has to be replicated here.
        /// Returns how many were actually granted.
        /// </summary>
        private static int GrantAbilities(Pawn pawn, object hediff, object comp, int budget)
        {
            if (budget <= 0) return 0;

            var paths = fUnlockedPaths.GetValue(hediff) as IList;
            if (paths == null || paths.Count == 0) return 0;

            var blank = fBlankAbility?.GetValue(null) as Def;
            var known = KnownAbilityDefs(comp);
            int granted = 0;

            foreach (object path in paths)
            {
                if (granted >= budget) break;
                if (path == null) continue;

                if (!(fAbilityLevels.GetValue(path) is Array tiers)) continue;

                for (int t = 0; t < tiers.Length && granted < budget; t++)
                {
                    if (!(tiers.GetValue(t) is Array tierAbilities)) continue;

                    for (int a = 0; a < tierAbilities.Length && granted < budget; a++)
                    {
                        var def = tierAbilities.GetValue(a) as Def;
                        if (def == null || (blank != null && def == blank)) continue;
                        if (known.Contains(def.defName)) continue;

                        try
                        {
                            mGiveAbility.Invoke(comp, new object[] { def });
                            known.Add(def.defName);
                            granted++;
                        }
                        catch { }
                    }
                }
            }

            if (granted > 0 && fPoints.GetValue(hediff) is int p)
                fPoints.SetValue(hediff, Mathf.Max(0, p - granted));

            return granted;
        }

        // ------------------------------------------------------------------ copy

        /// <summary>
        /// Exact-copies one pawn's VPE psycaster state onto another: psylink
        /// level, unlocked paths, every learned ability, and the leftover
        /// point pool, verbatim. Built for the Dungeons add-on's mirror fights
        /// ("your own psycaster, on the other side"), but deliberately generic.
        ///
        /// Unlike the rank bonus above this NEVER rolls anything: a source who
        /// is not a VPE caster produces no caster, and a source with three
        /// abilities produces exactly those three. Same reflection surface,
        /// same fail-open contract — with VPE absent or changed this is a
        /// silent no-op.
        /// </summary>
        public static void CopyPsycasts(Pawn source, Pawn target)
        {
            try
            {
                Resolve();
                if (!available || source?.health?.hediffSet == null || target?.health == null)
                    return;

                Hediff srcHediff = source.health.hediffSet.GetFirstHediffOfDef(implantDef);
                if (srcHediff == null)
                    return;   // the original is no caster, so neither is the copy

                object tgtHediff = GetOrCreatePsycastHediff(target);
                if (tgtHediff == null)
                    return;

                // Level through VPE's own ChangeLevel so the vanilla psylink
                // stays in sync; the points it credits are overwritten below
                // with the source's real pool, so nothing is double-granted.
                if (srcHediff is Hediff_Level src && tgtHediff is Hediff_Level tgt && src.level > tgt.level)
                    mChangeLevel.Invoke(tgtHediff, new object[] { src.level - tgt.level, false });

                if (fUnlockedPaths.GetValue(srcHediff) is IList srcPaths
                    && fUnlockedPaths.GetValue(tgtHediff) is IList tgtPaths)
                {
                    tgtPaths.Clear();
                    foreach (object path in srcPaths)
                        tgtPaths.Add(path);
                }

                object srcComp = GetAbilitiesComp(source);
                object tgtComp = GetAbilitiesComp(target);
                if (srcComp != null && tgtComp != null)
                {
                    PropertyInfo learned = AccessTools.Property(tCompAbilities, "LearnedAbilities");
                    HashSet<string> known = KnownAbilityDefs(tgtComp);
                    if (learned?.GetValue(srcComp) is IList list)
                    {
                        foreach (object ability in list)
                        {
                            if (ability == null) continue;
                            if (!(AccessTools.Field(ability.GetType(), "def")?.GetValue(ability) is Def d))
                                continue;
                            if (known.Contains(d.defName)) continue;
                            try
                            {
                                mGiveAbility.Invoke(tgtComp, new object[] { d });
                                known.Add(d.defName);
                            }
                            catch { }
                        }
                    }
                }

                if (fPoints.GetValue(srcHediff) is int points)
                    fPoints.SetValue(tgtHediff, points);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] CopyPsycasts failed for {target?.LabelShortCap}: {ex.Message}");
            }
        }

        /// <summary>
        /// Makes a pawn a psycaster of ONE named path, at a named psylink
        /// level, with every ability on that path granted — an authored
        /// caster, not a rolled one.
        ///
        /// Built for boss characters who must cast a specific school every
        /// time (the Dungeons add-on's tower warden is a Conflagrator by
        /// design, not by dice), but deliberately generic: pass any
        /// PsycasterPathDef defName. Same reflection surface and the same
        /// fail-open contract as everything else here — no VPE, no-op.
        ///
        /// Ability grants walk the path from tier 1 upward, which is what
        /// satisfies VPE's prerequisites without replicating its rules.
        /// </summary>
        public static void GrantFullPath(Pawn pawn, string pathDefName, int psylinkLevel)
        {
            try
            {
                Resolve();
                if (!available || pawn == null || string.IsNullOrEmpty(pathDefName))
                    return;

                object hediff = GetOrCreatePsycastHediff(pawn);
                object comp = GetAbilitiesComp(pawn);
                if (hediff == null || comp == null)
                    return;

                // Level first: points are credited by ChangeLevel, and the
                // ability walk below spends them.
                if (hediff is Hediff_Level levelled)
                {
                    int target = Mathf.Min(psylinkLevel, MaxPsycastLevel());
                    if (target > levelled.level)
                        mChangeLevel.Invoke(hediff, new object[] { target - levelled.level, false });
                }

                // Find the named path in VPE's own database.
                object path = null;
                if (pAllPathDefs.GetValue(null) is IList all)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (all[i] is Def d && d.defName == pathDefName)
                        {
                            path = all[i];
                            break;
                        }
                    }
                }
                if (path == null)
                {
                    Log.Warning($"[Isekai Leveling] GrantFullPath: no VPE path named '{pathDefName}'.");
                    return;
                }

                var unlocked = fUnlockedPaths.GetValue(hediff) as IList;
                if (unlocked == null || !unlocked.Contains(path))
                    mUnlockPath.Invoke(hediff, new[] { path });

                // Every ability on the path, tier by tier. No budget: the
                // point of an authored caster is the COMPLETE school.
                var known = KnownAbilityDefs(comp);
                if (fAbilityLevels.GetValue(path) is Array tiers)
                {
                    for (int t = 0; t < tiers.Length; t++)
                    {
                        if (!(tiers.GetValue(t) is Array tierAbilities))
                            continue;
                        var blank = fBlankAbility?.GetValue(null) as Def;
                        for (int a = 0; a < tierAbilities.Length; a++)
                        {
                            var def = tierAbilities.GetValue(a) as Def;
                            if (def == null || (blank != null && def == blank)) continue;
                            if (known.Contains(def.defName)) continue;
                            try
                            {
                                mGiveAbility.Invoke(comp, new object[] { def });
                                known.Add(def.defName);
                            }
                            catch { }
                        }
                    }
                }

                // Whatever points remain go into stat upgrades rather than
                // sitting unused on a pawn who will never open the UI.
                if (fPoints.GetValue(hediff) is int p && p > 0)
                {
                    mImproveStats.Invoke(hediff, new object[] { p });
                    fPoints.SetValue(hediff, 0);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] GrantFullPath failed for {pawn?.LabelShortCap}: {ex.Message}");
            }
        }

        private static HashSet<string> KnownAbilityDefs(object comp)
        {
            var known = new HashSet<string>();
            try
            {
                PropertyInfo learned = AccessTools.Property(tCompAbilities, "LearnedAbilities");
                if (learned?.GetValue(comp) is IList list)
                {
                    foreach (object ability in list)
                    {
                        if (ability == null) continue;
                        FieldInfo defField = AccessTools.Field(ability.GetType(), "def");
                        if (defField?.GetValue(ability) is Def d) known.Add(d.defName);
                    }
                }
            }
            catch { }
            return known;
        }
    }
}
