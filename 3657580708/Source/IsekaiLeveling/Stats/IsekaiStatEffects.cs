using System;
using System.Collections.Generic;
using RimWorld;
using IsekaiLeveling.Compatibility;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.Stats
{
    /// <summary>How an effect's number reads.</summary>
    public enum StatEffectUnit
    {
        /// <summary>A multiplier, 1 = unchanged; shown as "+30%".</summary>
        Multiplier,
        /// <summary>An offset on a stat the game shows in percent; shown as "+30%".</summary>
        Percent,
        /// <summary>An offset on the skill-level input of hit, dodge and accuracy; "+1.2 skill lv".</summary>
        SkillLevels,
        /// <summary>A flat offset; "+12".</summary>
        Number,
        /// <summary>Expected extra quality tiers on crafted items; "+0.25 tiers".</summary>
        QualityTiers,
    }

    /// <summary>
    /// What each Isekai stat does to a humanlike pawn, in ONE place, for every window
    /// that says so.
    ///
    /// Players could not match the levelling window with the mod options or with the game
    /// ("ranged damage" is a DEX slider and appeared nowhere in DEX's text). The window
    /// built its own numbers in three copies, and they had drifted from the game: ranged
    /// damage, weapon range, caravan speed, crafting quality, XP gain and bond chance were
    /// missing; hit, dodge and accuracy were shown as percentages when they are skill
    /// levels; hard caps and soft caps were not applied; three Rimworld of Magic lines and
    /// a "plant harvest yield" did nothing in the game; the affected-stats list reserved 35
    /// rows for 39.
    ///
    /// Each entry is the formula the game applies: Stats/IsekaiStatParts.cs,
    /// Patches/StatPatches.cs (health, bleeding, aging, XP, psyfocus),
    /// MobRanking/RangedDamageScaling.cs, Patches/RangedRangePatch.cs and
    /// Patches/XPPatches.cs (crafting quality). Class passives, class gimmicks and the
    /// per-level bonuses are left out: the vanilla stat breakdown shows them on their own.
    /// CHANGE BOTH: a formula changed in the game code must be changed here.
    ///
    /// "Effective" values have the pawn's trait effectiveness applied (Mighty, Agile,
    /// Genius...), as StatPart_IsekaiBase.GetStatValue does; the few hooks that read the
    /// raw stat (health, bleeding, pain, aging, XP, psyfocus, crafting) use the raw value.
    /// </summary>
    public static class IsekaiStatEffects
    {
        /// <summary>A pawn's six stats, raw and as the game reads them (traits applied).</summary>
        public struct Values
        {
            private float[] raw;
            private float[] eff;

            public float Raw(IsekaiStatType t) => raw != null ? raw[(int)t] : IsekaiStatAllocation.BASE_STAT_VALUE;
            public float Eff(IsekaiStatType t) => eff != null ? eff[(int)t] : IsekaiStatAllocation.BASE_STAT_VALUE;

            /// <summary>Stats in IsekaiStatType order; pawn and level give the trait effectiveness (no pawn: none).</summary>
            public static Values For(Pawn pawn, int level, int str, int dex, int vit, int intel, int wis, int cha)
            {
                var v = new Values
                {
                    raw = new float[] { str, dex, vit, intel, wis, cha },
                    eff = new float[6],
                };
                for (int i = 0; i < 6; i++)
                {
                    float r = v.raw[i];
                    float mult = 1f;
                    if (pawn != null)
                    {
                        try { mult = IsekaiTraitHelper.GetStatEffectiveness(pawn, (IsekaiStatType)i, level); }
                        catch { mult = 1f; }
                    }
                    v.eff[i] = mult != 1f ? 5f + (r - 5f) * mult : r;
                }
                return v;
            }

            /// <summary>The same stats with one of them replaced.</summary>
            public static Values For(Pawn pawn, int level, IsekaiStatAllocation stats, IsekaiStatType replaced, int value)
            {
                int Get(IsekaiStatType t) => t == replaced ? value : (stats?.GetStat(t) ?? IsekaiStatAllocation.BASE_STAT_VALUE);
                return For(pawn, level,
                    Get(IsekaiStatType.Strength), Get(IsekaiStatType.Dexterity), Get(IsekaiStatType.Vitality),
                    Get(IsekaiStatType.Intelligence), Get(IsekaiStatType.Wisdom), Get(IsekaiStatType.Charisma));
            }
        }

        public sealed class Effect
        {
            public readonly string labelKey;
            /// <summary>The stat it is listed under.</summary>
            public readonly IsekaiStatType stat;
            /// <summary>The other stat, for an effect that averages two.</summary>
            public readonly IsekaiStatType? with;
            public readonly StatEffectUnit unit;
            public readonly bool lowerIsBetter;
            public readonly bool rimWorldOfMagic;
            /// <summary>Only matters with Royalty (psylinks): neural heat and psyfocus.</summary>
            public readonly bool royalty;
            private readonly Func<Values, float> formula;

            public Effect(string labelKey, IsekaiStatType stat, StatEffectUnit unit, Func<Values, float> formula,
                          bool lowerIsBetter = false, IsekaiStatType? with = null, bool rimWorldOfMagic = false,
                          bool royalty = false)
            {
                this.labelKey = labelKey;
                this.stat = stat;
                this.unit = unit;
                this.formula = formula;
                this.lowerIsBetter = lowerIsBetter;
                this.with = with;
                this.rimWorldOfMagic = rimWorldOfMagic;
                this.royalty = royalty;
            }

            public string Label => labelKey.Translate();
            public bool Involves(IsekaiStatType t) => stat == t || with == t;
            public bool Shown => (!rimWorldOfMagic || ModCompatibility.RimWorldOfMagicActive)
                                 && (!royalty || ModsConfig.RoyaltyActive);

            public float ValueAt(Values v)
            {
                try
                {
                    float r = formula(v);
                    return float.IsNaN(r) || float.IsInfinity(r) ? Neutral : r;
                }
                catch { return Neutral; }
            }

            public float Neutral => unit == StatEffectUnit.Multiplier ? 1f : 0f;
        }

        private static float SoftCap(float value, float min, float cap) => StatPart_IsekaiBase.SoftCap(value, min, cap);
        private static float SoftFloor(float value, float floor, float max) => StatPart_IsekaiBase.SoftFloor(value, floor, max);

        private const IsekaiStatType STR = IsekaiStatType.Strength;
        private const IsekaiStatType DEX = IsekaiStatType.Dexterity;
        private const IsekaiStatType VIT = IsekaiStatType.Vitality;
        private const IsekaiStatType INT = IsekaiStatType.Intelligence;
        private const IsekaiStatType WIS = IsekaiStatType.Wisdom;
        private const IsekaiStatType CHA = IsekaiStatType.Charisma;

        private static float D(Values v, IsekaiStatType t) => v.Eff(t) - 5f;      // effective points above base
        private static float RawD(Values v, IsekaiStatType t) => v.Raw(t) - 5f;   // raw points above base

        /// <summary>Health multiplier from VIT: raw, never below 1 (Patch_HealthBonus; pain and bleeding use it too).</summary>
        private static float HealthMult(Values v) => 1f + Mathf.Max(0f, RawD(v, VIT)) * IsekaiLevelingSettings.VIT_MaxHealth;

        /// <summary>Every effect, in the order the windows list them (by stat, Rimworld of Magic last in each).</summary>
        public static readonly List<Effect> All = new List<Effect>
        {
            // ── STR ── StatPart_IsekaiMeleeDamage, _CarryCapacity, _MiningSpeed
            new Effect("Isekai_Effect_MeleeDamage", STR, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, STR) * IsekaiLevelingSettings.STR_MeleeDamage, 0.5f, 10f)),
            new Effect("Isekai_Effect_CarryCapacity", STR, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, STR) * IsekaiLevelingSettings.STR_CarryCapacity, 0.5f, 10f)),
            new Effect("Isekai_Effect_MiningSpeed", STR, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, STR) * IsekaiLevelingSettings.STR_MiningSpeed, 0.5f, 10f)),

            // ── VIT ── Patch_HealthBonus, _BleedRateReduction, VitAgingFactor (raw); the stat parts (effective)
            new Effect("Isekai_Effect_MaxHealth", VIT, StatEffectUnit.Multiplier, HealthMult),
            new Effect("Isekai_Effect_HealthRegen", VIT, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, VIT) * IsekaiLevelingSettings.VIT_HealthRegen, 0.5f, 10f)),
            new Effect("Isekai_Effect_ToxicResist", VIT, StatEffectUnit.Percent,
                v => Mathf.Clamp(D(v, VIT) * IsekaiLevelingSettings.VIT_ToxicResist, -0.1f, 0.95f)),
            new Effect("Isekai_Effect_ImmunityGain", VIT, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, VIT) * IsekaiLevelingSettings.VIT_ImmunityGain, 0.5f, 5f)),
            new Effect("Isekai_Effect_DamageTaken", VIT, StatEffectUnit.Multiplier,
                v => Mathf.Clamp(1f / (1f + Mathf.Max(0f, D(v, VIT)) * IsekaiLevelingSettings.VIT_DamageReduction), 0.05f, 1.1f),
                lowerIsBetter: true),
            new Effect("Isekai_Effect_SharpArmor", VIT, StatEffectUnit.Percent,
                v => Mathf.Clamp(D(v, VIT) * 0.008f, 0f, 0.80f)),
            new Effect("Isekai_Effect_BluntArmor", VIT, StatEffectUnit.Percent,
                v => Mathf.Clamp(D(v, VIT) * 0.01f, 0f, 0.95f)),
            new Effect("Isekai_Effect_HeatArmor", VIT, StatEffectUnit.Percent,
                v => Mathf.Clamp(D(v, VIT) * 0.007f, 0f, 0.70f)),
            // PainShockThreshold has a vanilla maxValue of 0.99: on the human base of 0.80 the
            // bonus can add 0.19 at most, which the default rate reaches at VIT 11.
            new Effect("Isekai_Effect_PainThreshold", VIT, StatEffectUnit.Percent,
                v => Mathf.Min(Mathf.Max(0f, (HealthMult(v) - 1f) * 0.80f),
                               Mathf.Max(0f, StatDefOf.PainShockThreshold.maxValue - 0.80f))),
            new Effect("Isekai_Effect_BleedRate", VIT, StatEffectUnit.Multiplier,
                v => 1f / HealthMult(v), lowerIsBetter: true),
            new Effect("Isekai_Effect_RestRate", VIT, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, VIT) * IsekaiLevelingSettings.VIT_RestRate, 0.5f, 3f)),
            // VitAgingFactor slows ADULT aging (1/f); shown as that speed, because a lifespan
            // percentage overstated it (adult years only: a human at f = 2 lives +84%, not +100%).
            new Effect("Isekai_Effect_AdultAging", VIT, StatEffectUnit.Multiplier,
                v => 1f / (1f + Mathf.Max(0f, RawD(v, VIT)) * IsekaiLevelingSettings.VIT_LifespanFactor),
                lowerIsBetter: true),
            new Effect("Isekai_Effect_RoM_MaxStamina", VIT, StatEffectUnit.Multiplier,
                v => 1f + Mathf.Clamp(RawD(v, VIT) * 0.02f, -0.08f, 2f), rimWorldOfMagic: true),
            new Effect("Isekai_Effect_RoM_ChiMax", VIT, StatEffectUnit.Multiplier,
                v => 1f + Mathf.Clamp(RawD(v, VIT) * 0.02f, -0.08f, 2f), rimWorldOfMagic: true),

            // ── DEX ── the stat parts, RangedDamageScaling, Patch_IsekaiRangedRange
            new Effect("Isekai_Effect_MoveSpeed", DEX, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, DEX) * IsekaiLevelingSettings.DEX_MoveSpeed, 0.5f, 5f)),
            new Effect("Isekai_Effect_CaravanSpeed", DEX, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, DEX) * IsekaiLevelingSettings.DEX_CaravanSpeed, 1f, 3f)),
            new Effect("Isekai_Effect_MeleeHit", DEX, StatEffectUnit.SkillLevels,
                v => SoftCap(D(v, DEX) * IsekaiLevelingSettings.DEX_MeleeHitChance, -0.1f, 50f)),
            new Effect("Isekai_Effect_DodgeChance", DEX, StatEffectUnit.SkillLevels,
                v => SoftCap(D(v, DEX) * IsekaiLevelingSettings.DEX_MeleeDodge, -0.1f, 50f)),
            new Effect("Isekai_Effect_ShootingAccuracy", DEX, StatEffectUnit.SkillLevels,
                v => SoftCap(D(v, DEX) * IsekaiLevelingSettings.DEX_ShootingAccuracy, -0.1f, 50f)),
            new Effect("Isekai_Effect_AimingDelay", DEX, StatEffectUnit.Multiplier,
                v => SoftFloor(1f - D(v, DEX) * IsekaiLevelingSettings.DEX_AimingTime, 0.05f, 1.5f),
                lowerIsBetter: true),
            new Effect("Isekai_Effect_RangedDamage", DEX, StatEffectUnit.Multiplier,
                v => SoftCap(1f + Mathf.Max(0f, D(v, DEX)) * IsekaiLevelingSettings.DEX_RangedDamageHuman, 1f, 3f)),
            new Effect("Isekai_Effect_WeaponRange", DEX, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, DEX) * IsekaiLevelingSettings.DEX_RangedRange, 1f, 2f)),
            new Effect("Isekai_Effect_RoM_StaminaRegen", DEX, StatEffectUnit.Multiplier,
                v => 1f + Mathf.Clamp(RawD(v, DEX) * 0.015f, -0.06f, 1.5f), rimWorldOfMagic: true),
            new Effect("Isekai_Effect_RoM_MightCooldown", DEX, StatEffectUnit.Multiplier,
                v => Mathf.Clamp(1f - RawD(v, DEX) * 0.008f, 0.3f, 1.08f), lowerIsBetter: true, rimWorldOfMagic: true),
            new Effect("Isekai_Effect_RoM_StaminaCost", DEX, StatEffectUnit.Multiplier,
                v => Mathf.Clamp(1f - RawD(v, DEX) * 0.008f, 0.3f, 1.08f), lowerIsBetter: true, rimWorldOfMagic: true),

            // ── INT ── the stat parts; Patch_CraftQualityXP (raw)
            new Effect("Isekai_Effect_WorkSpeed", INT, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, INT) * IsekaiLevelingSettings.INT_WorkSpeed, 0.5f, 5f)),
            new Effect("Isekai_Effect_ResearchSpeed", INT, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, INT) * IsekaiLevelingSettings.INT_ResearchSpeed, 0.5f, 5f)),
            new Effect("Isekai_Effect_LearningRate", INT, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, INT) * IsekaiLevelingSettings.INT_LearningSpeed, 0.5f, 100f)),
            new Effect("Isekai_Effect_HackingSpeed", INT, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, INT) * 0.02f, 0.5f, 5f)),
            new Effect("Isekai_Effect_CraftingQuality", INT, StatEffectUnit.QualityTiers,
                v => Mathf.Max(0f, RawD(v, INT) * IsekaiLevelingSettings.INT_CraftingQuality)),
            new Effect("Isekai_Effect_RoM_MaxMana", INT, StatEffectUnit.Multiplier,
                v => 1f + Mathf.Clamp(RawD(v, INT) * 0.02f, -0.08f, 2f), rimWorldOfMagic: true),
            new Effect("Isekai_Effect_RoM_MagicCooldown", INT, StatEffectUnit.Multiplier,
                v => Mathf.Clamp(1f - RawD(v, INT) * 0.008f, 0.3f, 1.08f), lowerIsBetter: true, rimWorldOfMagic: true),
            // Psionic energy never drops below its base, so a low INT costs nothing there.
            new Effect("Isekai_Effect_RoM_PsionicMax", INT, StatEffectUnit.Multiplier,
                v => 1f + Mathf.Clamp(RawD(v, INT) * 0.02f, 0f, 2f), rimWorldOfMagic: true),

            // ── WIS ── Patch_XPGain and the Royalty psyfocus patch (raw); the stat parts
            new Effect("Isekai_Effect_XPGain", WIS, StatEffectUnit.Multiplier,
                v => 1f + RawD(v, WIS) * 0.02f),
            new Effect("Isekai_Effect_MentalBreakThreshold", WIS, StatEffectUnit.Percent,
                v => -Mathf.Clamp(D(v, WIS) * IsekaiLevelingSettings.WIS_MentalBreak, -0.1f, 0.34f), lowerIsBetter: true),
            new Effect("Isekai_Effect_MeditationGain", WIS, StatEffectUnit.Percent,
                v => SoftCap(D(v, WIS) * IsekaiLevelingSettings.WIS_MeditationFocus, -0.1f, 1.5f)),
            new Effect("Isekai_Effect_TendQuality", WIS, StatEffectUnit.Percent,
                v => Mathf.Clamp(D(v, WIS) * IsekaiLevelingSettings.WIS_MedicalTendQuality, -0.1f, 0.5f)),
            new Effect("Isekai_Effect_SurgerySuccess", WIS, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, WIS) * IsekaiLevelingSettings.WIS_SurgerySuccess, 0.5f, 4f)),
            new Effect("Isekai_Effect_TrainAnimal", WIS, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, WIS) * IsekaiLevelingSettings.WIS_TrainAnimal, 0.5f, 3f)),
            new Effect("Isekai_Effect_GatherYield", WIS, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, WIS) * IsekaiLevelingSettings.WIS_AnimalGatherYield, 0.5f, 3f)),
            new Effect("Isekai_Effect_PsychicSensitivity", WIS, StatEffectUnit.Multiplier,
                v => SoftCap(1f + ((v.Eff(INT) + v.Eff(WIS)) / 2f - 5f) * IsekaiLevelingSettings.WIS_PsychicSensitivity, 0.5f, 5f),
                with: INT),
            new Effect("Isekai_Effect_NeuralHeatLimit", WIS, StatEffectUnit.Number,
                v => SoftCap(((v.Eff(VIT) + v.Eff(WIS)) / 2f - 5f) * IsekaiLevelingSettings.WIS_NeuralHeatLimit, -10f, 150f),
                with: VIT, royalty: true),
            new Effect("Isekai_Effect_NeuralRecovery", WIS, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, WIS) * IsekaiLevelingSettings.WIS_NeuralHeatRecovery, 0.5f, 5f), royalty: true),
            new Effect("Isekai_Effect_PsyfocusCost", WIS, StatEffectUnit.Multiplier,
                v => Mathf.Clamp(1f - RawD(v, WIS) * IsekaiLevelingSettings.WIS_PsyfocusCost, 0.3f, 1.2f),
                lowerIsBetter: true, royalty: true),
            new Effect("Isekai_Effect_RoM_ManaRegen", WIS, StatEffectUnit.Multiplier,
                v => 1f + Mathf.Clamp(RawD(v, WIS) * 0.015f, -0.06f, 1.5f), rimWorldOfMagic: true),
            new Effect("Isekai_Effect_RoM_ManaCost", WIS, StatEffectUnit.Multiplier,
                v => Mathf.Clamp(1f - RawD(v, WIS) * 0.008f, 0.3f, 1.08f), lowerIsBetter: true, rimWorldOfMagic: true),

            // ── CHA ── the stat parts
            new Effect("Isekai_Effect_SocialImpact", CHA, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, CHA) * IsekaiLevelingSettings.CHA_SocialImpact, 0.5f, 4f)),
            new Effect("Isekai_Effect_Negotiation", CHA, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, CHA) * IsekaiLevelingSettings.CHA_NegotiationAbility, 0.5f, 4f)),
            new Effect("Isekai_Effect_TradePriceImprove", CHA, StatEffectUnit.Percent,
                v => Mathf.Clamp(D(v, CHA) * IsekaiLevelingSettings.CHA_TradePrice, -0.05f, 0.3f)),
            new Effect("Isekai_Effect_Taming", CHA, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, CHA) * 0.015f, 0.5f, 3f)),
            new Effect("Isekai_Effect_BondChance", CHA, StatEffectUnit.Multiplier,
                v => SoftCap(1f + D(v, CHA) * 0.01f, 0.5f, 3f)),
            new Effect("Isekai_Effect_ArrestSuccess", CHA, StatEffectUnit.Percent,
                v => Mathf.Clamp(D(v, CHA) * IsekaiLevelingSettings.CHA_ArrestSuccess, -0.1f, 0.5f)),
            new Effect("Isekai_Effect_RoM_SummonDuration", CHA, StatEffectUnit.Multiplier,
                v => 1f + Mathf.Clamp(RawD(v, CHA) * 0.02f, -0.08f, 3f), rimWorldOfMagic: true),
        };

        /// <summary>The effects a stat has (an effect of two stats counts for both), Rimworld of Magic's only with it.</summary>
        public static IEnumerable<Effect> For(IsekaiStatType stat)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Shown && All[i].Involves(stat)) yield return All[i];
        }

        /// <summary>"+30%", "-15%", "+1.2 skill lv", "+12", "+0.25 tiers".</summary>
        public static string Format(Effect e, float value) => FormatValue(e.unit, value);

        /// <summary>A value in its unit, signed, as every stat window prints it.</summary>
        public static string FormatValue(StatEffectUnit unit, float value)
        {
            switch (unit)
            {
                case StatEffectUnit.Multiplier: return Signed((value - 1f) * 100f, "0.#") + "%";
                case StatEffectUnit.Percent: return Signed(value * 100f, "0.#") + "%";
                case StatEffectUnit.SkillLevels: return "Isekai_Effect_SkillLevels".Translate(Signed(value, "0.0#"));
                case StatEffectUnit.QualityTiers: return "Isekai_Effect_QualityTiers".Translate(Signed(value, "0.0#"));
                default: return Signed(value, "0.#");
            }
        }

        /// <summary>+1 if going from one value to the other is better for the pawn, -1 if worse, 0 if unchanged.</summary>
        public static int Direction(Effect e, float from, float to)
        {
            if (Mathf.Abs(to - from) < 0.0001f) return 0;
            bool up = to > from;
            return up != e.lowerIsBetter ? 1 : -1;
        }

        private static string Signed(float v, string format)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) v = 0f;
            int digits = format == "0.#" ? 1 : 2;
            double r = Math.Round(v, digits, MidpointRounding.AwayFromZero);
            if (r == 0d) r = 0d;   // no "-0": .NET on RimWorld 1.7 prints a negative zero's sign
            string s = r.ToString(format);
            return r > 0d ? "+" + s : s;
        }
    }
}
