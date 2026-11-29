using UnityEngine;
using Verse;

namespace IsekaiLeveling.MobRanking
{
    /// <summary>
    /// Represents a mob's rank tier from F (weakest) to SSS (strongest)
    /// </summary>
    public enum MobRankTier
    {
        F = 0,
        E = 1,
        D = 2,
        C = 3,
        B = 4,
        A = 5,
        S = 6,
        SS = 7,
        SSS = 8,
        // Nation is not naturally rolled — only assigned via SetRankOverride
        // (used for world bosses and faction-tier quest targets).
        Nation = 9
    }

    /// <summary>
    /// How harshly the world is ranked. The enum VALUE is the number of rungs the
    /// power-derived rank moves by, so the setting needs no lookup table.
    ///
    /// Calibration is the thrumbo, because everyone knows what one is worth: it sits
    /// at combatPower 500, which is SS on the shipped bands. Super Easy drops it to A,
    /// Easy to S, Normal leaves it SS, Hard pushes it to SSS.
    ///
    /// This exists because the bands are calibrated on VANILLA, where the toughest
    /// ordinary animal is that thrumbo. A megafauna or fantasy bestiary mod ships
    /// creatures that start where vanilla ends, so its whole roster lands SS and the
    /// ladder stops discriminating. Rather than guess one compromise curve that suits
    /// neither playstyle, the ceiling is handed to the player.
    /// </summary>
    public enum MobRankDifficulty
    {
        SuperEasy = -2,
        Easy = -1,
        Normal = 0,
        Hard = 1
    }

    /// <summary>
    /// Static utility class for mob rank calculations and display
    /// </summary>
    public static class MobRankUtility
    {
        // ── THE rank ladder ─────────────────────────────────────────────────────
        // Single source of truth for level -> rank. This used to be copy-pasted into
        // eleven different files, so adding a tier meant editing all eleven and any
        // miss showed as (for example) the aura saying SSS while the status tab said
        // Nation. Everything now routes through here.
        //
        // Nation is the world-threat cap: reachable at 800, and MaxLevel tops out at
        // NATION_MAX_LEVEL so it is a real ceiling rather than an open-ended climb.
        public const int NATION_MIN_LEVEL = 800;
        public const int NATION_MAX_LEVEL = 1600;

        private static readonly (int minLevel, MobRankTier tier)[] LevelLadder = new[]
        {
            (NATION_MIN_LEVEL, MobRankTier.Nation),
            (401, MobRankTier.SSS),
            (201, MobRankTier.SS),
            (101, MobRankTier.S),
            (51,  MobRankTier.A),
            (26,  MobRankTier.B),
            (18,  MobRankTier.C),
            (11,  MobRankTier.D),
            (6,   MobRankTier.E),
        };

        /// <summary>Rank tier for a level. The one ladder every caller should use.</summary>
        public static MobRankTier TierFromLevel(int level)
        {
            foreach (var (minLevel, tier) in LevelLadder)
                if (level >= minLevel) return tier;
            return MobRankTier.F;
        }

        /// <summary>Rank string for a level ("F".."SSS", "Nation").</summary>
        public static string RankStringFromLevel(int level) => GetRankString(TierFromLevel(level));

        /// <summary>Lowest level that qualifies for a tier.</summary>
        public static int MinLevelForTier(MobRankTier tier)
        {
            foreach (var (minLevel, t) in LevelLadder)
                if (t == tier) return minLevel;
            return 1;
        }

        /// <summary>
        /// Progression title shown in the status tab and HUD ("Awakened" .. "Overlord",
        /// and "Calamity" at Nation). Central so the three UI copies cannot drift.
        /// </summary>
        public static string GetProgressionTitle(string rank)
        {
            switch (rank)
            {
                case "Nation": return "Isekai_Title_Nation".Translate();
                case "SSS": return "Isekai_Title_Overlord".Translate();
                case "SS": return "Isekai_Title_Monarch".Translate();
                case "S": return "Isekai_Title_Legend".Translate();
                case "A": return "Isekai_Title_Hero".Translate();
                case "B": return "Isekai_Title_Champion".Translate();
                case "C": return "Isekai_Title_Warrior".Translate();
                case "D": return "Isekai_Title_Adventurer".Translate();
                case "E": return "Isekai_Title_Apprentice".Translate();
                case "F": return "Isekai_Title_Awakened".Translate();
                default: return "";
            }
        }

        public static string GetProgressionTitle(MobRankTier tier) => GetProgressionTitle(GetRankString(tier));

        /// <summary>
        /// Get the display string for a rank tier
        /// </summary>
        public static string GetRankString(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation: return "Nation";
                case MobRankTier.SSS: return "SSS";
                case MobRankTier.SS: return "SS";
                case MobRankTier.S: return "S";
                case MobRankTier.A: return "A";
                case MobRankTier.B: return "B";
                case MobRankTier.C: return "C";
                case MobRankTier.D: return "D";
                case MobRankTier.E: return "E";
                case MobRankTier.F: return "F";
                default: return "?";
            }
        }

        /// <summary>
        /// Get the color associated with a rank tier
        /// </summary>
        public static Color GetRankColor(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation: return new Color(1f, 0.2f, 0.2f);   // Crimson — faction-tier menace
                case MobRankTier.SSS: return new Color(1f, 0.9f, 0.3f);      // Brilliant Gold
                case MobRankTier.SS: return new Color(1f, 0.75f, 0.35f);     // Orange Gold
                case MobRankTier.S: return new Color(0.85f, 0.45f, 0.9f);    // Purple
                case MobRankTier.A: return new Color(0.4f, 0.9f, 0.55f);     // Green
                case MobRankTier.B: return new Color(0.45f, 0.7f, 1f);       // Blue
                case MobRankTier.C: return new Color(0.6f, 0.85f, 1f);       // Light Blue
                case MobRankTier.D: return new Color(0.75f, 0.75f, 0.78f);   // Silver
                case MobRankTier.E: return new Color(0.6f, 0.55f, 0.5f);     // Bronze
                case MobRankTier.F: return new Color(0.5f, 0.45f, 0.4f);     // Dark Bronze
                default: return Color.gray;
            }
        }

        /// <summary>
        /// Get a descriptive title for a rank tier
        /// </summary>
        public static string GetRankTitle(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation: return "Isekai_RankTitle_Nation".Translate();
                case MobRankTier.SSS: return "Isekai_RankTitle_SSS".Translate();
                case MobRankTier.SS: return "Isekai_RankTitle_SS".Translate();
                case MobRankTier.S: return "Isekai_RankTitle_S".Translate();
                case MobRankTier.A: return "Isekai_RankTitle_A".Translate();
                case MobRankTier.B: return "Isekai_RankTitle_B".Translate();
                case MobRankTier.C: return "Isekai_RankTitle_C".Translate();
                case MobRankTier.D: return "Isekai_RankTitle_D".Translate();
                case MobRankTier.E: return "Isekai_RankTitle_E".Translate();
                case MobRankTier.F: return "Isekai_RankTitle_F".Translate();
                default: return "Unknown";
            }
        }

        /// <summary>
        /// Calculate the BASE rank tier from threat score (before random variation)
        /// This determines the creature's rank range
        /// </summary>
        public static MobRankTier CalculateBaseRankFromThreatScore(float threatScore)
        {
            // Recalibrated thresholds - much stricter now
            // These represent the BASE rank, individual variation adds ±0-2 tiers
            // Camels/horses should be D-E, wolves C-D, bears B-C, thrumbos S+
            if (threatScore >= 1500f) return MobRankTier.S;      // Thrumbos, Mega creatures (can roll S-SSS)
            if (threatScore >= 800f) return MobRankTier.A;       // Elephants, Rhinoceros (can roll A-SS)
            if (threatScore >= 400f) return MobRankTier.B;       // Bears, Panthers, Large predators (can roll B-S)
            if (threatScore >= 200f) return MobRankTier.C;       // Wolves, Cougars (can roll C-A)
            if (threatScore >= 100f) return MobRankTier.D;       // Camels, Horses, Boars (can roll D-B)
            if (threatScore >= 40f) return MobRankTier.E;        // Dogs, Deer, medium animals (can roll E-C)
            if (threatScore >= 15f) return MobRankTier.F;        // Small animals like geese (can roll F-D)
            return MobRankTier.F;                                // Tiny creatures (F-E only)
        }

        /// <summary>
        /// Apply random variation to a base rank using a stable seed
        /// Higher tier upgrades are progressively rarer
        /// </summary>
        public static MobRankTier ApplyRandomVariation(MobRankTier baseRank, int seed, float threatScore)
        {
            // Use stable random based on pawn's unique ID
            System.Random rand = new System.Random(seed);
            float roll = (float)rand.NextDouble();
            
            // Determine max possible upgrade based on threat score
            int maxUpgrade = GetMaxUpgrade(threatScore);
            
            // Weighted random - higher upgrades are rarer
            // 60% stay at base, 25% +1, 10% +2, 5% +3 (if allowed)
            int upgrade = 0;
            if (roll > 0.95f && maxUpgrade >= 3)
                upgrade = 3;
            else if (roll > 0.85f && maxUpgrade >= 2)
                upgrade = 2;
            else if (roll > 0.60f && maxUpgrade >= 1)
                upgrade = 1;
            
            // Apply upgrade, capped at SSS
            int finalRank = Mathf.Min((int)baseRank + upgrade, (int)MobRankTier.SSS);
            
            return (MobRankTier)finalRank;
        }

        /// <summary>
        /// Determine maximum possible rank upgrade based on creature's threat level
        /// </summary>
        private static int GetMaxUpgrade(float threatScore)
        {
            // Bigger/stronger creatures have wider rank ranges
            if (threatScore >= 1500f) return 2;   // S base -> can reach SSS
            if (threatScore >= 800f) return 2;    // A base -> can reach S/SS
            if (threatScore >= 400f) return 2;    // B base -> can reach A/S
            if (threatScore >= 200f) return 2;    // C base -> can reach B/A
            if (threatScore >= 100f) return 2;    // D base -> can reach C/B
            if (threatScore >= 40f) return 2;     // E base -> can reach D/C
            if (threatScore >= 15f) return 2;     // F base -> can reach E/D
            return 1;                              // Tiny creatures: F base -> can reach E only
        }
        
        /// <summary>
        /// Get overall stat multiplier for a rank
        /// This significantly buffs higher rank creatures
        /// </summary>
        public static float GetRankStatMultiplier(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation: return 4.0f; // 4x stats - faction-tier
                case MobRankTier.SSS: return 3.0f;   // 3x stats - terrifying
                case MobRankTier.SS: return 2.5f;    // 2.5x stats
                case MobRankTier.S: return 2.0f;     // 2x stats
                case MobRankTier.A: return 1.6f;     // 60% stronger
                case MobRankTier.B: return 1.35f;    // 35% stronger
                case MobRankTier.C: return 1.15f;    // 15% stronger
                case MobRankTier.D: return 1.0f;     // Baseline
                case MobRankTier.E: return 0.9f;     // 10% weaker
                case MobRankTier.F: return 0.75f;    // 25% weaker
                default: return 1.0f;
            }
        }
        
        /// <summary>
        /// Get damage multiplier for a rank (affects melee and ranged damage)
        /// </summary>
        public static float GetRankDamageMultiplier(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation: return 3.0f;
                case MobRankTier.SSS: return 2.5f;
                case MobRankTier.SS: return 2.0f;
                case MobRankTier.S: return 1.7f;
                case MobRankTier.A: return 1.4f;
                case MobRankTier.B: return 1.25f;
                case MobRankTier.C: return 1.1f;
                case MobRankTier.D: return 1.0f;
                case MobRankTier.E: return 0.85f;
                case MobRankTier.F: return 0.7f;
                default: return 1.0f;
            }
        }
        
        /// <summary>
        /// Get health multiplier for a rank
        /// </summary>
        private static float RawHealthMultiplier(MobRankTier tier)
        {
            switch (tier)
            {
                // Bumped from 5.0 → 12.0: world bosses were folding to two factions
                // dogpiling them (e.g. Bulbfreak vs player + raid). Combined with the
                // BodySize x2.5 patch in WorldBossSizePatch this puts a Nation boss at
                // ~30x baseline body part HP, which holds up against 2 simultaneous
                // attacking factions while still being killable in a sustained fight.
                case MobRankTier.Nation: return 12.0f;
                case MobRankTier.SSS: return 3.5f;   // Extremely tanky
                case MobRankTier.SS: return 2.8f;
                case MobRankTier.S: return 2.2f;
                case MobRankTier.A: return 1.7f;
                case MobRankTier.B: return 1.4f;
                case MobRankTier.C: return 1.2f;
                case MobRankTier.D: return 1.0f;
                case MobRankTier.E: return 0.85f;
                case MobRankTier.F: return 0.7f;
                default: return 1.0f;
            }
        }
        
        /// <summary>
        /// Get armor bonus for a rank (added to existing armor)
        /// </summary>
        private static float RawArmorBonus(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation: return 0.65f;
                case MobRankTier.SSS: return 0.50f;  // +50% armor
                case MobRankTier.SS: return 0.40f;
                case MobRankTier.S: return 0.30f;
                case MobRankTier.A: return 0.20f;
                case MobRankTier.B: return 0.12f;
                case MobRankTier.C: return 0.05f;
                case MobRankTier.D: return 0f;
                case MobRankTier.E: return -0.05f;
                case MobRankTier.F: return -0.10f;
                default: return 0f;
            }
        }
        
        /// <summary>
        /// Get move speed multiplier for a rank
        /// </summary>
        private static float RawSpeedMultiplier(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation: return 1.5f;
                case MobRankTier.SSS: return 1.4f;
                case MobRankTier.SS: return 1.3f;
                case MobRankTier.S: return 1.2f;
                case MobRankTier.A: return 1.15f;
                case MobRankTier.B: return 1.08f;
                case MobRankTier.C: return 1.03f;
                case MobRankTier.D: return 1.0f;
                case MobRankTier.E: return 0.95f;
                case MobRankTier.F: return 0.9f;
                default: return 1.0f;
            }
        }
        

        // ── settings-scaled accessors ────────────────────────────────────────
        // The Mob Health / Armor / Speed sliders existed in the settings window with
        // labels, descriptions and defaults, but nothing ever read them: dragging one
        // did nothing at all. Applying them HERE rather than at the call sites means
        // all six consumers (MobRankComponent and MobRankStatPatches) pick them up,
        // and any future consumer gets them for free.
        //
        // The scaling matches what the slider descriptions promise and the house
        // pattern in StatPart_IsekaiMarketValue: the setting scales the DEVIATION from
        // baseline, so 0 means "no rank bonus at all", 1 is the shipped curve and 2
        // doubles the bonus. Scaling the raw multiplier instead would make a 0.5
        // setting push creatures below vanilla, which is not what "no bonus" means.

        private static float HealthSetting => IsekaiMod.Settings?.MobRankHealthMultiplier ?? 1f;
        private static float ArmorSetting  => IsekaiMod.Settings?.MobRankArmorMultiplier  ?? 1f;
        private static float SpeedSetting  => IsekaiMod.Settings?.MobRankSpeedMultiplier  ?? 1f;

        /// <summary>The world-difficulty rung shift, as a plain integer.</summary>
        public static int DifficultyShift =>
            (int)(IsekaiMod.Settings?.MobRankDifficulty ?? MobRankDifficulty.Normal);

        /// <summary>Translated name of a difficulty step.</summary>
        public static string DifficultyLabel(MobRankDifficulty d)
            => ("Isekai_MobRankDifficulty_" + d).Translate();

        /// <summary>
        /// "Thrumbo: SS" and so on, for the settings menu.
        ///
        /// DERIVED, not written out. The thrumbo's combatPower of 500 is run through the
        /// real band table under the chosen difficulty, so if the bands are ever retuned
        /// this label follows them instead of quietly lying to the player.
        /// </summary>
        public static string DifficultyExample(MobRankDifficulty d)
        {
            const float ThrumboCombatPower = 500f;
            MobRankTier tier = MobRankTier.F;
            foreach (var band in MobRankCalculator.RankBandTable)
            {
                if (ThrumboCombatPower >= band.power) { tier = band.tier; break; }
            }
            return "Isekai_MobRankDifficulty_Example".Translate(
                GetRankString(ShiftTier(tier, (int)d)));
        }

        /// <summary>
        /// Move a rank up or down the ladder, clamped to the F..SSS span.
        ///
        /// NATION IS NEVER REACHABLE THIS WAY, and that is the point of clamping at SSS
        /// rather than at the end of the enum. Nation is story-only: levelling a pawn to
        /// 800, being the Empire's leader, or an explicit SetRankOverride for a world
        /// boss. Letting Hard difficulty or a lucky variance roll promote an ordinary
        /// animal into it would put a national-calamity creature in a routine encounter.
        /// </summary>
        public static MobRankTier ShiftTier(MobRankTier tier, int delta)
        {
            if (delta == 0) return tier;
            int shifted = (int)tier + delta;
            if (shifted < (int)MobRankTier.F) shifted = (int)MobRankTier.F;
            if (shifted > (int)MobRankTier.SSS) shifted = (int)MobRankTier.SSS;
            return (MobRankTier)shifted;
        }

        /// <summary>Health multiplier for a rank, scaled by the Mob Health Multiplier setting.</summary>
        public static float GetRankHealthMultiplier(MobRankTier tier)
            => 1f + (RawHealthMultiplier(tier) - 1f) * HealthSetting;

        /// <summary>Move speed multiplier for a rank, scaled by the Mob Speed Multiplier setting.</summary>
        public static float GetRankSpeedMultiplier(MobRankTier tier)
            => 1f + (RawSpeedMultiplier(tier) - 1f) * SpeedSetting;

        /// <summary>Armor bonus for a rank, scaled by the Mob Armor Multiplier setting.
        /// Additive rather than a multiplier (0 at D baseline), so it scales directly.</summary>
        public static float GetRankArmorBonus(MobRankTier tier)
            => RawArmorBonus(tier) * ArmorSetting;

        /// <summary>
        /// Get XP reward multiplier for killing this rank creature
        /// </summary>
        /// <summary>
        /// Builds a flavorful name for an elite creature ("Bonecrusher the Bear", etc.).
        /// Used by MobRankComponent when an animal rolls or is forced into the elite state.
        /// Falls back to the kind label if no flavor adjective fits the rank.
        /// </summary>
        public static string GenerateEliteName(Pawn pawn, MobRankTier rank)
        {
            if (pawn == null) return "Unknown";

            string kindLabel = pawn.kindDef?.LabelCap.ToString()
                               ?? pawn.def?.LabelCap.ToString()
                               ?? "Beast";

            // Stable seed so the same pawn keeps the same elite name across saves
            System.Random rng = new System.Random(pawn.thingIDNumber + 31337);
            string[] adjectives = GetEliteAdjectivesForRank(rank);
            string adjective = adjectives[rng.Next(adjectives.Length)];

            return $"{adjective} the {kindLabel}";
        }

        private static string[] GetEliteAdjectivesForRank(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation:
                case MobRankTier.SSS:
                    return new[] { "Worldrender", "Skyeater", "Doomspeaker", "Voidmaw", "Ashking" };
                case MobRankTier.SS:
                    return new[] { "Bonecrusher", "Stormfang", "Direhorn", "Nightreaver" };
                case MobRankTier.S:
                    return new[] { "Ironhide", "Bloodmane", "Frostclaw", "Shadowstalker" };
                case MobRankTier.A:
                    return new[] { "Grimjaw", "Sharpfang", "Wildhowl", "Brokentusk" };
                case MobRankTier.B:
                    return new[] { "Scarred", "Cunning", "Restless", "Old" };
                case MobRankTier.C:
                    return new[] { "Mean", "Stubborn", "Wary", "Limping" };
                default:
                    return new[] { "Strange", "Quiet", "Lone" };
            }
        }

        public static float GetRankXPRewardMultiplier(MobRankTier tier)
        {
            switch (tier)
            {
                case MobRankTier.Nation: return 50.0f; // 750 XP — once-in-a-game payout
                case MobRankTier.SSS: return 25.0f;  // 375 XP
                case MobRankTier.SS: return 15.0f;   // 225 XP
                case MobRankTier.S: return 10.0f;    // 150 XP
                case MobRankTier.A: return 6.0f;     // 90 XP
                case MobRankTier.B: return 4.0f;     // 60 XP
                case MobRankTier.C: return 2.5f;     // 37 XP
                case MobRankTier.D: return 1.5f;     // 22 XP
                case MobRankTier.E: return 1.0f;     // 15 XP
                case MobRankTier.F: return 0.6f;     // 9 XP
                default: return 1.0f;
            }
        }
    }
}
