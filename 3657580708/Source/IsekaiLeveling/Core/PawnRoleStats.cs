using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace IsekaiLeveling
{
    /// <summary>
    /// What a generated pawn is actually built to do. Drives how its stat points are spent.
    /// </summary>
    public enum IsekaiPawnRole
    {
        Melee,      // brawlers, slashers, tribal warriors
        Ranged,     // gunners, snipers, archers
        Scholar,    // researchers, crafters, ordinary settlement folk
        Speaker,    // traders, faction leaders, negotiators
        Healer,     // doctors, medics
    }

    /// <summary>
    /// Spends a generated NPC's stat points where its role would actually have put them.
    ///
    /// The roll in <see cref="PawnStatGenerator.GenerateStatsForRank"/> is uniform random, which
    /// is why an S-rank could end up stacked in CHA and INT and lose outright to a focused
    /// A-rank. This pass RE-SPENDS the exact same number of points along the pawn's role, so
    /// power finally tracks rank.
    ///
    /// Two properties make this safe to bolt on:
    ///   - Level is 1 + totalAllocated / pointsPerLevel, so preserving the TOTAL preserves the
    ///     pawn's level and rank exactly. Nothing drifts and no save breaks.
    ///   - Class auto-assignment (TreeAutoAssigner.PickClass) is stat-weighted, so shaping the
    ///     stats first makes the constellation agree for free: a STR/VIT raider becomes a
    ///     Knight or Berserker, a DEX shooter a Ranger, an INT settler a Mage or Crafter.
    ///
    /// MUST run where the pawn is fully built. During ThingWithComps.InitializeComps (where
    /// stats are first rolled) RimWorld has NOT yet assigned pawn.kindDef, and no equipment or
    /// skills exist, so role detection there would silently fall through to a default forever.
    /// </summary>
    public static class PawnRoleStats
    {
        // Share of points going into the role's two stats. The rest is spread over the other
        // four so pawns stay people rather than stat blocks.
        private const float ROLE_SHARE = 0.75f;
        // How that share splits between primary and secondary, jittered per pawn so two
        // raiders of the same role are not identical.
        private const float PRIMARY_OF_ROLE_MIN = 0.58f;
        private const float PRIMARY_OF_ROLE_MAX = 0.70f;
        // Some pawns keep their free-form roll: the scholarly raider, the brawling merchant.
        private const float ODDBALL_CHANCE = 0.15f;

        public static (IsekaiStatType primary, IsekaiStatType secondary) StatsFor(IsekaiPawnRole role)
        {
            switch (role)
            {
                case IsekaiPawnRole.Melee:   return (IsekaiStatType.Strength,     IsekaiStatType.Vitality);
                case IsekaiPawnRole.Ranged:  return (IsekaiStatType.Dexterity,    IsekaiStatType.Vitality);
                case IsekaiPawnRole.Speaker: return (IsekaiStatType.Charisma,     IsekaiStatType.Wisdom);
                case IsekaiPawnRole.Healer:  return (IsekaiStatType.Wisdom,       IsekaiStatType.Intelligence);
                default:                     return (IsekaiStatType.Intelligence, IsekaiStatType.Wisdom);
            }
        }

        /// <summary>
        /// Works out what a pawn is for. The equipped weapon is the primary signal because it
        /// is mod-agnostic: it works with Combat Extended and any modded weapon, where parsing
        /// kindDef weaponTags strings would not. Falls back to combat skills, then civilian
        /// skills, so modded factions classify sensibly without a hardcoded kind list.
        /// </summary>
        public static IsekaiPawnRole DetectRole(Pawn pawn)
        {
            try
            {
                ThingWithComps weapon = pawn?.equipment?.Primary;
                if (weapon?.def != null)
                {
                    if (weapon.def.IsRangedWeapon) return IsekaiPawnRole.Ranged;
                    if (weapon.def.IsMeleeWeapon) return IsekaiPawnRole.Melee;
                }

                bool fighter = pawn?.kindDef?.isFighter ?? false;
                Pawn_SkillTracker skills = pawn?.skills;

                if (skills != null)
                {
                    int shooting = SkillLevel(skills, SkillDefOf.Shooting);
                    int melee = SkillLevel(skills, SkillDefOf.Melee);

                    if (fighter || shooting >= 6 || melee >= 6)
                        return shooting >= melee ? IsekaiPawnRole.Ranged : IsekaiPawnRole.Melee;

                    bool isTrader = (pawn.kindDef != null && pawn.kindDef.trader)
                                    || (pawn.Faction != null && pawn.Faction.leader == pawn);
                    if (isTrader) return IsekaiPawnRole.Speaker;

                    // Civilian: let their best civilian skill decide.
                    int social = SkillLevel(skills, SkillDefOf.Social);
                    int medicine = SkillLevel(skills, SkillDefOf.Medicine);
                    int intel = SkillLevel(skills, SkillDefOf.Intellectual);

                    if (medicine > intel && medicine > social) return IsekaiPawnRole.Healer;
                    if (social > intel && social > medicine) return IsekaiPawnRole.Speaker;
                    return IsekaiPawnRole.Scholar;
                }

                if (fighter) return IsekaiPawnRole.Melee;
            }
            catch { /* classification is cosmetic; fall through to the safe default */ }
            return IsekaiPawnRole.Scholar;
        }

        private static int SkillLevel(Pawn_SkillTracker skills, SkillDef def)
        {
            if (def == null) return 0;
            SkillRecord rec = skills.GetSkill(def);
            return rec == null ? 0 : rec.Level;
        }

        /// <summary>True for pawns this system is allowed to reshape.</summary>
        public static bool ShouldApply(Pawn pawn, IsekaiComponent comp)
        {
            if (!IsekaiLevelingSettings.enableRoleBasedStats) return false;
            if (pawn == null || comp == null || comp.stats == null) return false;
            if (pawn.RaceProps == null || !pawn.RaceProps.Humanlike) return false;
            // Player choice: colonists keep their free-form rolls. A null faction counts as
            // "leave alone" so pawns still mid-generation for the player are never touched.
            if (pawn.Faction == null || pawn.Faction.IsPlayer) return false;
            return true;
        }

        /// <summary>
        /// Re-spends the pawn's already-allocated stat points along its role. Preserves the
        /// total exactly, so level and rank are unchanged.
        /// </summary>
        public static void ApplyRoleDistribution(Pawn pawn, IsekaiComponent comp)
        {
            try
            {
                // Authored characters keep their authored spread.
                if (comp != null && comp.forgeLocked) return;
                if (!ShouldApply(pawn, comp)) return;

                IsekaiStatAllocation stats = comp.stats;
                int total = stats.TotalAllocatedPoints;
                if (total <= 0) return;

                // Leave the outliers exactly as rolled.
                if (Rand.Value < ODDBALL_CHANCE) return;

                var pair = StatsFor(DetectRole(pawn));
                int primary = (int)pair.primary;
                int secondary = (int)pair.secondary;

                float primaryOfRole = Rand.Range(PRIMARY_OF_ROLE_MIN, PRIMARY_OF_ROLE_MAX);
                int rolePoints = RoundToInt(total * ROLE_SHARE);
                int primaryPoints = RoundToInt(rolePoints * primaryOfRole);
                int secondaryPoints = rolePoints - primaryPoints;
                int restPoints = total - rolePoints;

                int[] add = new int[6];
                add[primary] += primaryPoints;
                add[secondary] += secondaryPoints;

                // Spread the remainder over the non-role stats so nobody sits at a flat base.
                if (restPoints > 0)
                {
                    List<int> others = new List<int>();
                    for (int i = 0; i < 6; i++)
                        if (i != primary && i != secondary) others.Add(i);
                    if (others.Count == 0) others.Add(primary);
                    for (int i = 0; i < restPoints; i++)
                        add[others[i % others.Count]]++;
                }

                WriteAllocation(stats, add);
                comp.InvalidateStatCache();
            }
            catch (Exception e)
            {
                Log.WarningOnce("[Isekai] Role stat distribution failed: " + e.Message, 0x0A57);
            }
        }

        /// <summary>
        /// Writes the allocation, clamping to the per-stat cap and re-homing any points that
        /// would be lost to it, so the pawn keeps exactly the total it started with.
        /// </summary>
        private static void WriteAllocation(IsekaiStatAllocation stats, int[] add)
        {
            int baseVal = IsekaiStatAllocation.BASE_STAT_VALUE;
            int cap = IsekaiStatAllocation.GetEffectiveMaxStat();
            int room = Math.Max(0, cap - baseVal);

            int overflow = 0;
            for (int i = 0; i < 6; i++)
            {
                if (add[i] > room)
                {
                    overflow += add[i] - room;
                    add[i] = room;
                }
            }

            while (overflow > 0)
            {
                bool placed = false;
                for (int i = 0; i < 6 && overflow > 0; i++)
                {
                    if (add[i] < room)
                    {
                        int give = Math.Min(room - add[i], overflow);
                        add[i] += give;
                        overflow -= give;
                        placed = true;
                    }
                }
                if (!placed) break;   // every stat capped; the remainder is unspendable
            }

            for (int i = 0; i < 6; i++)
                stats.SetStat((IsekaiStatType)i, baseVal + add[i]);
        }

        private static int RoundToInt(float v)
        {
            return (int)Math.Round(v, MidpointRounding.AwayFromZero);
        }
    }
}
