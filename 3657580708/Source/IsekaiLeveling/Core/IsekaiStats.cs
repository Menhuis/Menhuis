using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling
{
    /// <summary>
    /// Represents the core RPG stats for the Isekai system
    /// </summary>
    public enum IsekaiStatType
    {
        Strength,       // Melee damage, carry capacity, mining speed
        Dexterity,      // Move speed, attack speed, dodge
        Vitality,       // Health, resistance
        Intelligence,   // Work speed, research speed
        Wisdom,         // XP gain, skill learning
        Charisma        // Social impact, trade prices
    }

    /// <summary>
    /// Manages the stat allocation system for a pawn
    /// </summary>
    public class IsekaiStatAllocation : IExposable
    {
        // Base stats (allocated by player)
        public int strength = 5;
        public int dexterity = 5;
        public int vitality = 5;
        public int intelligence = 5;
        public int wisdom = 5;
        public int charisma = 5;

        // Points available to allocate
        public int availableStatPoints = 0;

        // Constants
        public const int BASE_STAT_VALUE = 5;
        public const int MAX_STAT_VALUE = 9999; // Effectively unlimited
        public const int STAT_POINTS_PER_LEVEL = 3;
        
        /// <summary>
        /// Get the effective max stat value based on settings
        /// </summary>
        public static int GetEffectiveMaxStat()
        {
            if (IsekaiMod.Settings == null) return MAX_STAT_VALUE;
            return IsekaiMod.Settings.MaxStatCap > 0 ? IsekaiMod.Settings.MaxStatCap : MAX_STAT_VALUE;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref strength, "strength", BASE_STAT_VALUE);
            Scribe_Values.Look(ref dexterity, "dexterity", BASE_STAT_VALUE);
            Scribe_Values.Look(ref vitality, "vitality", BASE_STAT_VALUE);
            Scribe_Values.Look(ref intelligence, "intelligence", BASE_STAT_VALUE);
            Scribe_Values.Look(ref wisdom, "wisdom", BASE_STAT_VALUE);
            Scribe_Values.Look(ref charisma, "charisma", BASE_STAT_VALUE);
            Scribe_Values.Look(ref availableStatPoints, "availableStatPoints", 0);
        }

        public int GetStat(IsekaiStatType stat)
        {
            switch (stat)
            {
                case IsekaiStatType.Strength: return strength;
                case IsekaiStatType.Dexterity: return dexterity;
                case IsekaiStatType.Vitality: return vitality;
                case IsekaiStatType.Intelligence: return intelligence;
                case IsekaiStatType.Wisdom: return wisdom;
                case IsekaiStatType.Charisma: return charisma;
                default: return BASE_STAT_VALUE;
            }
        }

        public void SetStat(IsekaiStatType stat, int value)
        {
            int maxStat = GetEffectiveMaxStat();
            value = System.Math.Max(1, System.Math.Min(maxStat, value));
            switch (stat)
            {
                case IsekaiStatType.Strength: strength = value; break;
                case IsekaiStatType.Dexterity: dexterity = value; break;
                case IsekaiStatType.Vitality: vitality = value; break;
                case IsekaiStatType.Intelligence: intelligence = value; break;
                case IsekaiStatType.Wisdom: wisdom = value; break;
                case IsekaiStatType.Charisma: charisma = value; break;
            }
        }

        public bool AllocatePoint(IsekaiStatType stat)
        {
            if (availableStatPoints <= 0) return false;
            if (GetStat(stat) >= GetEffectiveMaxStat()) return false;

            SetStat(stat, GetStat(stat) + 1);
            availableStatPoints--;
            return true;
        }

        /// <summary>
        /// Allocate multiple points to a stat at once.
        /// Returns the number of points actually allocated.
        /// </summary>
        public int AllocatePoints(IsekaiStatType stat, int amount)
        {
            int allocated = 0;
            int max = GetEffectiveMaxStat();
            for (int i = 0; i < amount; i++)
            {
                if (availableStatPoints <= 0) break;
                if (GetStat(stat) >= max) break;
                SetStat(stat, GetStat(stat) + 1);
                availableStatPoints--;
                allocated++;
            }
            return allocated;
        }

        /// <summary>
        /// Get the number of points to allocate based on held modifier keys.
        /// Normal click = 1, Shift = 5, Ctrl = 20, Ctrl+Shift = 100
        /// </summary>
        public static int GetBulkAmount()
        {
            bool shift = Event.current.shift;
            bool ctrl = Event.current.control;
            if (ctrl && shift) return 100;
            if (ctrl) return 20;
            if (shift) return 5;
            return 1;
        }

        public void OnLevelUp()
        {
            availableStatPoints += IsekaiLevelingSettings.skillPointsPerLevel;
        }

        public int TotalAllocatedPoints => 
            (strength - BASE_STAT_VALUE) + 
            (dexterity - BASE_STAT_VALUE) + 
            (vitality - BASE_STAT_VALUE) + 
            (intelligence - BASE_STAT_VALUE) + 
            (wisdom - BASE_STAT_VALUE) + 
            (charisma - BASE_STAT_VALUE);

        /// <summary>
        /// Get the stat modifier as a multiplier (e.g., 1.0 = 100%, 1.5 = 150%)
        /// Base stat of 5 = 1.0x, each point above/below changes by 2%
        /// </summary>
        public float GetStatMultiplier(IsekaiStatType stat)
        {
            int value = GetStat(stat);
            // 5 = 1.0, 10 = 1.1, 50 = 1.9, 100 = 2.9
            return 1f + (value - BASE_STAT_VALUE) * 0.02f;
        }

        /// <summary>
        /// Get stat bonus as a flat value for additive stats
        /// </summary>
        public float GetStatBonus(IsekaiStatType stat, float perPointBonus)
        {
            int value = GetStat(stat);
            return (value - BASE_STAT_VALUE) * perPointBonus;
        }
    }

    /// <summary>
    /// Static helper to get stat descriptions and icons
    /// </summary>
    public static class IsekaiStatInfo
    {
        public static string GetStatName(IsekaiStatType stat)
        {
            switch (stat)
            {
                case IsekaiStatType.Strength: return "Strength";
                case IsekaiStatType.Dexterity: return "Dexterity";
                case IsekaiStatType.Vitality: return "Vitality";
                case IsekaiStatType.Intelligence: return "Intelligence";
                case IsekaiStatType.Wisdom: return "Wisdom";
                case IsekaiStatType.Charisma: return "Charisma";
                default: return "Unknown";
            }
        }

        public static string GetStatAbbreviation(IsekaiStatType stat)
        {
            switch (stat)
            {
                case IsekaiStatType.Strength: return "STR";
                case IsekaiStatType.Dexterity: return "DEX";
                case IsekaiStatType.Vitality: return "VIT";
                case IsekaiStatType.Intelligence: return "INT";
                case IsekaiStatType.Wisdom: return "WIS";
                case IsekaiStatType.Charisma: return "CHA";
                default: return "???";
            }
        }

        /// <summary>
        /// The stat's description, the levelling window's text (Isekai_Desc_*). Kept for
        /// callers outside this mod; it used to be a hardcoded English list of its own.
        /// </summary>
        public static string GetStatDescription(IsekaiStatType stat)
        {
            switch (stat)
            {
                case IsekaiStatType.Strength: return "Isekai_Desc_STR".Translate();
                case IsekaiStatType.Dexterity: return "Isekai_Desc_DEX".Translate();
                case IsekaiStatType.Vitality: return "Isekai_Desc_VIT".Translate();
                case IsekaiStatType.Intelligence: return "Isekai_Desc_INT".Translate();
                case IsekaiStatType.Wisdom: return "Isekai_Desc_WIS".Translate();
                case IsekaiStatType.Charisma: return "Isekai_Desc_CHA".Translate();
                default: return "Unknown stat.";
            }
        }

        /// <summary>
        /// What a stat at <paramref name="value"/> does, one line per effect, every other stat
        /// at base and no traits, from Stats.IsekaiStatEffects like the levelling window. It
        /// used to work its numbers out on its own, most of them wrong (no caller was left).
        /// </summary>
        public static string GetStatEffects(IsekaiStatType stat, int value)
        {
            var v = Stats.IsekaiStatEffects.Values.For(null, 1, null, stat, value);
            var lines = new List<string>();
            foreach (Stats.IsekaiStatEffects.Effect e in Stats.IsekaiStatEffects.For(stat))
                lines.Add($"{e.Label} {Stats.IsekaiStatEffects.Format(e, e.ValueAt(v))}");
            return string.Join("\n", lines);
        }

        // ==================== CREATURE-SPECIFIC VERSIONS ====================
        // Animals don't research, meditate, negotiate, etc. Show only applicable bonuses.

        public static string GetCreatureStatDescription(IsekaiStatType stat)
        {
            switch (stat)
            {
                case IsekaiStatType.Strength:     return "Isekai_CreatureDesc_STR".Translate();
                case IsekaiStatType.Dexterity:    return "Isekai_CreatureDesc_DEX".Translate();
                case IsekaiStatType.Vitality:     return "Isekai_CreatureDesc_VIT".Translate();
                case IsekaiStatType.Intelligence: return "Isekai_CreatureDesc_INT".Translate();
                case IsekaiStatType.Wisdom:       return "Isekai_CreatureDesc_WIS".Translate();
                case IsekaiStatType.Charisma:     return "Isekai_CreatureDesc_CHA".Translate();
                default:                          return "Unknown stat.";
            }
        }

        /// <summary>Localized short stat name for the creature window title.</summary>
        public static string GetCreatureStatName(IsekaiStatType stat)
        {
            switch (stat)
            {
                case IsekaiStatType.Strength:     return "Isekai_StatNameOnly_STR".Translate();
                case IsekaiStatType.Dexterity:    return "Isekai_StatNameOnly_DEX".Translate();
                case IsekaiStatType.Vitality:     return "Isekai_StatNameOnly_VIT".Translate();
                case IsekaiStatType.Intelligence: return "Isekai_StatNameOnly_INT".Translate();
                case IsekaiStatType.Wisdom:       return "Isekai_StatNameOnly_WIS".Translate();
                case IsekaiStatType.Charisma:     return "Isekai_StatNameOnly_CHA".Translate();
                default:                          return GetStatName(stat);
            }
        }

        /// <summary>
        /// What a stat does for a colony creature, as PlayerCreatureScaling applies it: the
        /// FULL stat value (base 5 already counts), times the tamed-animal retention. The old
        /// text also promised mining speed, damage taken, pain, bleeding and three INT and
        /// three CHA effects that creatures never get, and left out heat armour and the elite
        /// bonus. A colony mechanoid fights with its mechanitor's stats, not its own; only its
        /// WIS (XP) is its own.
        /// </summary>
        public static string GetCreatureStatEffects(IsekaiStatType stat, int value, float tamedRetention = 1f)
            => GetCreatureStatEffects(stat, value, tamedRetention, elite: false, mechanoid: false);

        public static string GetCreatureStatEffects(IsekaiStatType stat, int value, float tamedRetention, bool elite, bool mechanoid)
        {
            float full = Mathf.Max(0, value);
            float Mult(float perPoint) => 1f + full * perPoint * tamedRetention;
            float Offset(float perPoint) => full * perPoint * tamedRetention;
            string Line(string key, Stats.StatEffectUnit unit, float v) =>
                key.Translate() + " " + Stats.IsekaiStatEffects.FormatValue(unit, v);

            var lines = new List<string>();
            if (mechanoid && stat != IsekaiStatType.Wisdom)
            {
                lines.Add("Isekai_CreatureEffect_Mechanitor".Translate());
                return string.Join("\n", lines);
            }

            switch (stat)
            {
                case IsekaiStatType.Strength:
                    lines.Add(Line("Isekai_Effect_MeleeDamage", Stats.StatEffectUnit.Multiplier, Mult(IsekaiLevelingSettings.STR_MeleeDamage)));
                    lines.Add(Line("Isekai_Effect_CarryCapacity", Stats.StatEffectUnit.Multiplier, Mult(IsekaiLevelingSettings.STR_CarryCapacity)));
                    if (elite) lines.Add("Isekai_CreatureEffect_EliteSTR".Translate());
                    break;
                case IsekaiStatType.Dexterity:
                    lines.Add(Line("Isekai_Effect_MoveSpeed", Stats.StatEffectUnit.Multiplier, Mult(IsekaiLevelingSettings.DEX_MoveSpeed)));
                    lines.Add(Line("Isekai_Effect_MeleeHit", Stats.StatEffectUnit.SkillLevels, Offset(IsekaiLevelingSettings.DEX_MeleeHitChance)));
                    lines.Add(Line("Isekai_Effect_DodgeChance", Stats.StatEffectUnit.SkillLevels, Offset(IsekaiLevelingSettings.DEX_MeleeDodge)));
                    // RangedDamageScaling.GetCreatureRangedMult: the creature-and-mech rate.
                    lines.Add(Line("Isekai_Effect_RangedDamage", Stats.StatEffectUnit.Multiplier, Mult(IsekaiLevelingSettings.DEX_RangedDamage)));
                    if (elite) lines.Add("Isekai_CreatureEffect_EliteDEX".Translate());
                    break;
                case IsekaiStatType.Vitality:
                    lines.Add(Line("Isekai_Effect_MaxHealth", Stats.StatEffectUnit.Multiplier, Mult(IsekaiLevelingSettings.VIT_MaxHealth)));
                    lines.Add(Line("Isekai_Effect_HealthRegen", Stats.StatEffectUnit.Multiplier, Mult(IsekaiLevelingSettings.VIT_HealthRegen)));
                    lines.Add(Line("Isekai_Effect_ImmunityGain", Stats.StatEffectUnit.Multiplier, Mult(IsekaiLevelingSettings.VIT_ImmunityGain)));
                    lines.Add(Line("Isekai_Effect_RestRate", Stats.StatEffectUnit.Multiplier, Mult(IsekaiLevelingSettings.VIT_RestRate)));
                    lines.Add(Line("Isekai_Effect_ToxicResist", Stats.StatEffectUnit.Percent, Offset(IsekaiLevelingSettings.VIT_ToxicResist)));
                    lines.Add(Line("Isekai_Effect_SharpArmor", Stats.StatEffectUnit.Percent, Offset(0.008f)));
                    lines.Add(Line("Isekai_Effect_BluntArmor", Stats.StatEffectUnit.Percent, Offset(0.01f)));
                    lines.Add(Line("Isekai_Effect_HeatArmor", Stats.StatEffectUnit.Percent, Offset(0.007f)));
                    // StatPatches.VitAgingFactor: the full VIT for a creature, no retention; adults
                    // age at 1/f.
                    lines.Add(Line("Isekai_Effect_AdultAging", Stats.StatEffectUnit.Multiplier,
                        1f / (1f + full * IsekaiLevelingSettings.VIT_LifespanFactor)));
                    if (elite) lines.Add("Isekai_CreatureEffect_EliteVIT".Translate());
                    break;
                case IsekaiStatType.Wisdom:
                    // MobRankComponent.GainXP: the full WIS, no retention. A mechanoid gains
                    // creature XP only with its setting on.
                    if (mechanoid && !IsekaiLevelingSettings.EnableMechCreatureXP)
                        lines.Add("Isekai_CreatureEffect_None".Translate());
                    else
                        lines.Add(Line("Isekai_Effect_XPGain", Stats.StatEffectUnit.Multiplier, 1f + full * 0.02f));
                    break;
                default:
                    lines.Add("Isekai_CreatureEffect_None".Translate());
                    break;
            }
            return string.Join("\n", lines);
        }
    }
}
