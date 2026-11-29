using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.MobRanking
{
    /// <summary>
    /// DEX raises the RANGED damage of player creatures and mechs.
    ///
    /// WHY THIS EXISTS. Reported by a player: "we can level up melee dmg for animals. Does
    /// it work for archers? or only their fists are upgraded?" They were right. A tamed
    /// creature's STR raises MeleeDamageFactor, and DEX gives it speed, dodge and melee
    /// hit chance — every one of which is worthless to a creature whose attack is a
    /// ranged verb, and to a Militor whose whole contribution is its built-in gun. Those
    /// pawns levelled and got measurably nothing.
    ///
    /// The asymmetry exists because a humanlike's ranged output improves by BUYING A
    /// BETTER GUN, and accuracy plus range (which DEX already grants) is the right lever
    /// on top of that. A creature or a mech cannot go shopping: its weapon is part of its
    /// body, so the only place its growth can land is the damage itself.
    ///
    /// WHERE IT HOOKS. Vanilla has no pawn stat for ranged damage — the number lives on
    /// the projectile def — so this postfixes <c>Projectile.DamageAmount</c>, the virtual
    /// property every projectile (bullets and explosives alike) reads at impact, and
    /// scales by whatever the LAUNCHER is worth. Patching the base getter means a modded
    /// projectile that overrides it opts out, which is the safe direction to fail.
    ///
    /// WHO SCALES. Only the two groups that were starved:
    ///   • player-faction creatures, off their OWN DEX (retention-scaled like every other
    ///     tamed bonus, so the taming setting still governs it)
    ///   • player mechs, off their MECHANITOR'S DEX, matching how their accuracy,
    ///     speed and armour already scale
    /// Humanlikes are deliberately untouched: their guns are the upgrade path, and
    /// doubling down here would make DEX shooters outscale every other build.
    /// </summary>
    public static class RangedDamageScaling
    {
        /// <summary>Multiplier for a player creature's innate ranged attacks, from its own DEX.</summary>
        public static float GetCreatureRangedMult(MobRankComponent c)
        {
            if (c?.stats == null) return 1f;
            // ScaledMult mirrors the melee path exactly: full stat value (not value-5),
            // then the tamed-retention setting, so the creature stat window and the
            // damage actually dealt agree.
            return PlayerCreatureScaling.ScaledMultPublic(
                c.stats.dexterity, IsekaiLevelingSettings.DEX_RangedDamage);
        }

        /// <summary>Multiplier for a player mech's built-in guns, from the mechanitor's DEX.</summary>
        public static float GetMechRangedMult(Pawn mech)
        {
            var mechComp = MechScalingSystem.GetMechanitorComp(mech);
            if (mechComp?.stats == null) return 1f;
            // Mech bonuses are the mechanitor's investment expressed through the machine,
            // so this uses the value-above-base convention the other mech scalers use.
            return 1f + Math.Max(0, mechComp.stats.dexterity - 5) * IsekaiLevelingSettings.DEX_RangedDamage;
        }

        /// <summary>
        /// Humanlike ranged damage from DEX, deliberately a quarter of the creature rate
        /// and soft-capped.
        ///
        /// Humans have a real version of the same gap — a level 300 DEX shooter puts the
        /// same damage into a charge rifle as a fresh recruit — but they are not as starved
        /// as creatures, so the rate is smaller. Measured against the actual weapon defs,
        /// DEX already buys them about 1.2x to 2.1x fire rate (AimingDelayFactor shrinks
        /// the WARMUP; the between-shots cooldown it does not touch is what caps that), on
        /// top of accuracy and range. They can also buy better guns and put those guns
        /// through the Forge, which a creature's built-in attack can never do.
        ///
        /// Applies to every humanlike with the component, hostiles included, exactly like
        /// the STR melee damage part: enemies levelling on the same ladder is the mod's
        /// premise, and exempting them would make ranged enemies fall behind as the colony
        /// climbs.
        /// </summary>
        public static float GetHumanRangedMult(Pawn pawn, IsekaiComponent comp)
        {
            if (comp?.stats == null) return 1f;

            // Same DEX the other DEX bonuses read, trait effectiveness included, so the
            // character sheet number is the number driving this.
            float dex = comp.stats.dexterity;
            float traitMult = IsekaiTraitHelper.GetStatEffectiveness(pawn, IsekaiStatType.Dexterity, comp.currentLevel);
            if (traitMult != 1f) dex = 5f + (dex - 5f) * traitMult;

            float mult = 1f + Mathf.Max(0f, dex - 5f) * IsekaiLevelingSettings.DEX_RangedDamageHuman;
            if (float.IsNaN(mult) || float.IsInfinity(mult)) return 1f;
            return SoftCap(mult, 1f, HumanRangedCap);
        }

        /// <summary>
        /// Soft ceiling on the humanlike multiplier. Below it nothing changes; above it
        /// gains continue but shrink logarithmically, so DEX never reads as "stopped
        /// working" at high level while ranged damage still cannot run away from melee.
        /// Mirror of StatPart_IsekaiBase.SoftCap, which is protected and unreachable here.
        /// </summary>
        private const float HumanRangedCap = 3f;

        private static float SoftCap(float value, float min, float cap)
        {
            if (value < min) return min;
            if (value <= cap) return value;
            float softness = Mathf.Max(0.5f, cap * 0.5f);
            return cap + softness * Mathf.Log(1f + (value - cap) / softness);
        }

        /// <summary>
        /// Total ranged multiplier for whatever launched a projectile, or 1 for anything
        /// this system does not scale.
        /// </summary>
        public static float MultiplierFor(Thing launcher)
        {
            if (!(launcher is Pawn pawn) || pawn.Dead || pawn.RaceProps == null) return 1f;

            if (pawn.RaceProps.Humanlike)
            {
                if (IsekaiLevelingSettings.DEX_RangedDamageHuman <= 0f) return 1f;
                var hComp = IsekaiComponent.GetCached(pawn);
                return hComp == null ? 1f : GetHumanRangedMult(pawn, hComp);
            }

            // Creatures and mechs: player-side only. Wild and hostile creatures already
            // carry flat rank multipliers from MobRankStatPatches, and stacking this on
            // top would double-dip them.
            if (pawn.Faction == null || !pawn.Faction.IsPlayer) return 1f;

            if (pawn.RaceProps.IsMechanoid)
            {
                if (!IsekaiLevelingSettings.EnableMechanitorXP) return 1f;
                if (!MechScalingSystem.IsPlayerMech(pawn)) return 1f;
                return GetMechRangedMult(pawn);
            }

            if (!PlayerCreatureScaling.IsPlayerScalableCreature(pawn)) return 1f;
            return GetCreatureRangedMult(PlayerCreatureScaling.GetComp(pawn));
        }
    }

    [HarmonyPatch(typeof(Projectile), nameof(Projectile.DamageAmount), MethodType.Getter)]
    [HarmonyAfter("JellyCreative.IsekaiLeveling")]
    public static class Patch_ProjectileDamage_CreatureScaling
    {
        [HarmonyPostfix]
        public static void Postfix(Projectile __instance, ref int __result)
        {
            try
            {
                if (__result <= 0) return;
                float mult = RangedDamageScaling.MultiplierFor(__instance.Launcher);
                if (mult <= 1.0001f) return;
                // Round up: at low damage values a truncating cast would swallow small
                // multipliers entirely, so an early-level creature would see no change at
                // all and read this as broken.
                __result = Mathf.Max(__result + 1, Mathf.CeilToInt(__result * mult));
            }
            catch { /* never throw out of a damage query */ }
        }
    }
}
