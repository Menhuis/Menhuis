using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using UnityEngine;
using System;
using IsekaiLeveling.MobRanking;
using IsekaiLeveling.SkillTree;

namespace IsekaiLeveling.Patches
{
    // NOTE: Patch_StatBonuses was removed. Level-based bonuses (MoveSpeed, MeleeHitChance,
    // MeleeDodgeChance, ShootingAccuracyPawn, WorkSpeedGlobal, SocialImpact) are now delivered
    // through the existing StatPart classes in IsekaiStatParts.cs, wired via IsekaiStatPatches.xml.
    // This eliminates a Harmony postfix on StatWorker.GetValueUnfinalized — one of the most
    // frequently called methods in RimWorld — that ran on every stat query for every pawn.
    // Credit: Chiseled Cactus (performance analysis with Dubs Performance Analyzer)

    /// <summary>
    /// Apply health bonuses from Vitality stat.
    /// Performance-critical: Pawn.HealthScale getter is called very frequently.
    /// Uses cached component lookup to avoid O(n) GetComp scan.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.HealthScale), MethodType.Getter)]
    public static class Patch_HealthBonus
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance, ref float __result)
        {
            try
            {
                if (__instance == null || __instance.Dead || __instance.Destroyed) return;
                
                // O(1) cached lookup
                var comp = IsekaiComponent.GetCached(__instance);
                if (comp?.stats == null) return;
                
                // Vitality stat bonus to health
                int vit = comp.stats.vitality;
                float multiplier = 1f;
                
                if (vit > 5)
                {
                    float vitBonus = (vit - 5) * IsekaiLevelingSettings.VIT_MaxHealth;
                    multiplier += vitBonus;
                }
                
                // Passive tree MaxHealth bonus (applied to actual HP, not as DR)
                if (comp.passiveTree != null)
                {
                    float passiveMaxHP = comp.passiveTree.GetTotalBonus(PassiveBonusType.MaxHealth);
                    if (passiveMaxHP != 0f) multiplier += passiveMaxHP;
                }
                
                if (multiplier == 1f) return; // No change
                
                float newResult = __result * multiplier;
                
                if (!float.IsNaN(newResult) && !float.IsInfinity(newResult) && newResult > 0f)
                {
                    __result = newResult;
                }
            }
            catch (Exception)
            {
                // Silently ignore exceptions to prevent crashing RimHUD and other UI mods
            }
        }
    }

    /// <summary>
    /// Round body part max HP to the nearest integer for pawns with VIT health bonus.
    /// Uses cached component lookup on this hot path.
    /// </summary>
    [HarmonyPatch(typeof(BodyPartDef), nameof(BodyPartDef.GetMaxHealth))]
    public static class Patch_RoundBodyPartHealth
    {
        [HarmonyPostfix]
        public static void Postfix(ref float __result, Pawn pawn)
        {
            try
            {
                if (pawn == null || !pawn.RaceProps.Humanlike) return;

                // O(1) cached lookup
                var comp = IsekaiComponent.GetCached(pawn);
                if (comp == null) return;

                __result = Mathf.Max(Mathf.RoundToInt(__result), 1f);
            }
            catch { /* Silently ignore to protect UI mods */ }
        }
    }

    /// <summary>
    /// Apply Vitality-based bleed reduction to HediffSet.BleedRateTotal.
    /// Mirrors the formula advertised in Window_StatsAttribution: every point of
    /// vitality above the baseline divides bleed rate by (1 + diff * VIT_MaxHealth).
    /// Verified by IsekaiMod.VerifyCriticalPatches; missing this patch logs a CRITICAL.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_BleedRateReduction
    {
        // AccessTools resolves the property getter at runtime so we don't fight RimWorld
        // version drift; the verifier targets the same PropertyGetter to confirm it landed.
        public static MethodBase TargetMethod() =>
            AccessTools.PropertyGetter(typeof(HediffSet), nameof(HediffSet.BleedRateTotal));

        [HarmonyPostfix]
        public static void Postfix(HediffSet __instance, ref float __result)
        {
            try
            {
                if (__result <= 0f) return;

                Pawn pawn = __instance?.pawn;
                if (pawn == null || pawn.Dead || pawn.Destroyed) return;
                if (!pawn.RaceProps.Humanlike) return;

                var comp = IsekaiComponent.GetCached(pawn);
                if (comp?.stats == null) return;

                int vit = comp.stats.vitality;
                if (vit <= 5) return;

                float bonus = (vit - 5) * IsekaiLevelingSettings.VIT_MaxHealth;
                if (bonus <= 0f) return;

                float reduced = __result / (1f + bonus);
                if (!float.IsNaN(reduced) && !float.IsInfinity(reduced) && reduced >= 0f)
                {
                    __result = reduced;
                }
            }
            catch
            {
                // Bleed-rate getter is called on every pawn tick; never throw out of here.
            }
        }
    }

    /// <summary>
    /// Apply Wisdom bonus to XP gain
    /// </summary>
    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.GainXP))]
    public static class Patch_XPGain
    {
        [HarmonyPrefix]
        public static void Prefix(IsekaiComponent __instance, ref int amount)
        {
            try
            {
                if (__instance?.stats == null) return;
                
                // Apply Wisdom multiplier to XP gain
                float wisdomMult = __instance.stats.GetStatMultiplier(IsekaiStatType.Wisdom);
                if (!float.IsNaN(wisdomMult) && !float.IsInfinity(wisdomMult))
                {
                    amount = Mathf.RoundToInt(amount * wisdomMult);
                }
            }
            catch (Exception)
            {
                // Silently ignore
            }
        }
    }

    /// <summary>
    /// VIT slows biological aging — high-VIT pawns live longer.
    /// Accumulates fractional tick debt and periodically subtracts whole ticks
    /// from biological age to avoid floating-point drift.
    ///
    /// ONLY THE TICKS VANILLA ACTUALLY ADDED are slowed. The first version took back a
    /// share of the raw interval whatever vanilla had added, so wherever vanilla added
    /// fewer (Biotech's Ageless adds none past 18.5; slow-aging genes and the
    /// storyteller's adult aging rate add less) it subtracted ticks that were never
    /// given and the pawn aged BACKWARDS. Ageless was meant to be caught by a gene
    /// class-name check, but vanilla's Ageless is a plain Gene with an age curve, so the
    /// check never matched and an Ageless colonist with VIT drifted back to about
    /// fifteen. Measuring the real increment covers every such case without naming any.
    ///
    /// ADULTS ONLY. VIT stretches the years of a grown body; it does not hold a child
    /// back, which would only delay Biotech's growth moments and learning.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_AgeTracker), "TickBiologicalAge")]
    public static class Patch_LifespanBonus
    {
        // Fractional tick debt per pawn (keyed by thingIDNumber)
        private static readonly Dictionary<int, float> agingDebt = new Dictionary<int, float>();

        [HarmonyPrefix]
        public static void Prefix(long ___ageBiologicalTicksInt, out long __state)
        {
            __state = ___ageBiologicalTicksInt;
        }

        [HarmonyPostfix]
        public static void Postfix(Pawn ___pawn, ref long ___ageBiologicalTicksInt, long __state)
        {
            try
            {
                long added = ___ageBiologicalTicksInt - __state;
                if (added <= 0) return;

                float factor = AgingFactor(___pawn);
                if (factor <= 1f) return;

                // Aging proceeds at 1/factor speed: undo (1 - 1/factor) of what was added.
                int id = ___pawn.thingIDNumber;
                agingDebt.TryGetValue(id, out float debt);
                debt += (1f - 1f / factor) * added;

                if (debt >= 1f)
                {
                    int whole = (int)debt;
                    ___ageBiologicalTicksInt -= whole;
                    debt -= whole;
                }

                agingDebt[id] = debt;
            }
            catch (Exception)
            {
                // Silently ignore — aging continues normally if anything goes wrong
            }
        }

        /// <summary>How many times slower than normal this pawn ages right now; 1 = untouched.</summary>
        public static float AgingFactor(Pawn pawn)
        {
            if (pawn?.ageTracker == null || pawn.Dead) return 1f;
            if (!pawn.ageTracker.CurLifeStage.developmentalStage.Adult()) return 1f;
            return VitAgingFactor(pawn);
        }

        /// <summary>
        /// The factor VIT gives this pawn's adult years, whatever their age today:
        /// 1 + effective VIT × rate. Shared with the stats tab so both always agree.
        /// </summary>
        public static float VitAgingFactor(Pawn pawn)
        {
            float rate = IsekaiLevelingSettings.VIT_LifespanFactor;
            if (rate <= 0f || pawn == null) return 1f;

            float effectiveVit = 0f;

            // O(1) cached lookup for humanlike pawns
            var comp = IsekaiComponent.GetCached(pawn);
            if (comp?.stats != null)
            {
                effectiveVit = comp.stats.vitality - 5;   // the base 5 grants nothing
            }
            else
            {
                // Creature lifespan: try MobRankComponent (animals, mechs, etc.)
                var rankComp = pawn.TryGetComp<MobRankComponent>();
                if (rankComp != null && rankComp.statsInitialized && rankComp.stats != null)
                {
                    // Creatures use the full VIT value (not VIT-5 like pawns)
                    effectiveVit = rankComp.stats.vitality;
                }
            }

            return effectiveVit > 0f ? 1f + effectiveVit * rate : 1f;
        }

        /// <summary>
        /// Clean up debt tracking when a pawn is destroyed.
        /// Called from IsekaiComponent.PostDeSpawn.
        /// </summary>
        public static void CleanupPawn(int pawnId)
        {
            agingDebt.Remove(pawnId);
        }

        /// <summary>
        /// Clear all state. Called from Game.FinalizeInit to prevent cross-save leaks.
        /// </summary>
        public static void ClearAll()
        {
            agingDebt.Clear();
        }
    }

    /// <summary>
    /// Shows VIT's slower aging on the stats tab's "Life expectancy" line.
    ///
    /// That line is RaceProperties.lifeExpectancy, one number for the whole race, so a
    /// VIT 60 colonist read "80" like everyone else and players concluded VIT did nothing
    /// for lifespan. It does: past adulthood they age VitAgingFactor times slower, so the
    /// body reaches its race's life expectancy that much later. For the pawn being
    /// inspected the line now shows those calendar years, and its description says why.
    /// Races, defs and pawns VIT does not touch keep vanilla's line as it was.
    /// </summary>
    [HarmonyPatch(typeof(RaceProperties), nameof(RaceProperties.SpecialDisplayStats))]
    public static class Patch_LifeExpectancyDisplay
    {
        /// <summary>Vanilla's display order for that entry in RaceProperties.SpecialDisplayStats.</summary>
        private const int LifeExpectancyOrder = 4300;

        [HarmonyPostfix]
        public static IEnumerable<StatDrawEntry> Postfix(IEnumerable<StatDrawEntry> values,
                                                         RaceProperties __instance, StatRequest req)
        {
            Pawn pawn = req.Thing as Pawn;
            float factor = pawn != null ? Patch_LifespanBonus.VitAgingFactor(pawn) : 1f;
            string label = factor > 1f ? "StatsReport_LifeExpectancy".Translate().CapitalizeFirst() : null;

            foreach (StatDrawEntry entry in values)
            {
                if (label != null && entry.DisplayPriorityWithinCategory == LifeExpectancyOrder
                    && entry.LabelCap == label)
                {
                    yield return Rewrite(entry, __instance, pawn, factor);
                    continue;
                }
                yield return entry;
            }
        }

        private static StatDrawEntry Rewrite(StatDrawEntry entry, RaceProperties race, Pawn pawn, float factor)
        {
            try
            {
                // Only the adult span is stretched (see Patch_LifespanBonus).
                float baseYears = race.lifeExpectancy;
                float adultAge = Mathf.Clamp(pawn.ageTracker.AdultMinAge, 0f, baseYears);
                float years = adultAge + (baseYears - adultAge) * factor;

                string desc = "Stat_Race_LifeExpectancy_Desc".Translate() + "\n\n"
                    + "Isekai_LifeExpectancy_VIT".Translate(
                          (1f / factor).ToStringPercent().Named("SPEED"),
                          baseYears.ToStringByStyle(ToStringStyle.Integer).Named("BASE"),
                          years.ToStringByStyle(ToStringStyle.Integer).Named("YEARS"));

                return new StatDrawEntry(entry.category, "StatsReport_LifeExpectancy".Translate(),
                    years.ToStringByStyle(ToStringStyle.Integer), desc, LifeExpectancyOrder);
            }
            catch
            {
                return entry;   // vanilla's line is always an acceptable fallback
            }
        }
    }

    /// <summary>
    /// WIS reduces psyfocus cost when casting psycasts.
    /// Patches Ability.FinalPsyfocusCost to apply the actual cost reduction
    /// through the standard cost pipeline.
    /// Works with both vanilla Royalty and Vanilla Psycasts Expanded (VPE extends Ability).
    /// CONDITIONAL: Only patches if Royalty DLC is loaded (psyfocus requires Royalty).
    /// </summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.FinalPsyfocusCost))]
    public static class Patch_PsyfocusCostReduction
    {
        static bool Prepare() => ModLister.RoyaltyInstalled;

        /// <summary>
        /// Compute the WIS psyfocus cost multiplier for a pawn.
        /// Returns 1.0 if no reduction applies.
        /// Shared by the FinalPsyfocusCost postfix and the tooltip patch.
        /// </summary>
        public static float GetWisMultiplier(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed) return 1f;
            var comp = IsekaiComponent.GetCached(pawn);
            if (comp?.stats == null) return 1f;
            float wis = comp.stats.wisdom;
            // Configurable cost reduction per WIS point above base (5)
            float multiplier = 1f - (wis - 5) * IsekaiLevelingSettings.WIS_PsyfocusCost;
            return Mathf.Clamp(multiplier, 0.3f, 1.2f);
        }

        [HarmonyPostfix]
        public static void Postfix(Ability __instance, ref float __result)
        {
            try
            {
                if (__result <= 0f) return; // No cost to reduce
                __result *= GetWisMultiplier(__instance.pawn);
            }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// Patches the ability tooltip to display the WIS-modified psyfocus cost
    /// instead of the raw base cost. Vanilla tooltips read from
    /// AbilityDef.PsyfocusCost (raw statBases) and never call FinalPsyfocusCost,
    /// so the cost reduction from WIS would otherwise be invisible to the player.
    /// </summary>
    [HarmonyPatch(typeof(Ability), "get_Tooltip")]
    public static class Patch_PsyfocusCostTooltip
    {
        static bool Prepare() => ModLister.RoyaltyInstalled;

        [HarmonyPostfix]
        public static void Postfix(Ability __instance, ref string __result)
        {
            try
            {
                float baseCost = __instance.def.PsyfocusCost;
                if (baseCost <= 0f) return;

                float multiplier = Patch_PsyfocusCostReduction.GetWisMultiplier(__instance.pawn);
                if (Mathf.Approximately(multiplier, 1f)) return;

                float modifiedCost = baseCost * multiplier;
                
                // Always try to replace the displayed cost with the reduced value
                string oldCostStr = baseCost.ToStringPercent();
                string newCostStr = modifiedCost.ToStringPercent();
                
                string label = "AbilityPsyfocusCost".Translate();
                
                // Replace the base cost line with the modified cost (even if rounded values match,
                // the appended WIS line below provides visibility)
                if (oldCostStr != newCostStr)
                {
                    string oldLine = label + ": " + oldCostStr;
                    string newLine = label + ": " + newCostStr;
                    if (__result.Contains(oldLine))
                    {
                        __result = __result.Replace(oldLine, newLine);
                    }
                }
                
                // Always append a WIS reduction line so the player sees the effect,
                // even when rounding hides the change (e.g. 2% → 1.76% both display "2%")
                float reductionPct = (1f - multiplier) * 100f;
                __result += "\n" + "Isekai_WIS_PsyfocusCostReduction".Translate(reductionPct.ToString("F1"));
            }
            catch (Exception) { }
        }
    }
}
