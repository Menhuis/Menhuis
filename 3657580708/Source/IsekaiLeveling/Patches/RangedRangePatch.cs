using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// DEX extends how far an equipped ranged weapon can shoot.
    ///
    /// Range is not a pawn stat in vanilla. It lives on the weapon as
    /// <c>VerbProperties.range</c>, so there is no StatDef to hang a StatPart on the way
    /// every other Isekai bonus works. There are two candidate hooks:
    ///
    ///   <c>RangedWeapon_RangeMultiplier</c>  a real StatDef, but only
    ///       <see cref="Verb_LaunchProjectile"/> reads it. <c>Verb_ShootBeam</c> derives
    ///       straight from <c>Verb</c>, so Biotech's beam mech weapons would silently
    ///       get nothing. It is also <c>alwaysHide</c>, so the bonus would never appear
    ///       in a tooltip anyway.
    ///
    ///   <c>VerbProperties.AdjustedRange</c>  the single funnel. <c>Verb.EffectiveRange</c>
    ///       is <c>verbProps.AdjustedRange(this, Caster)</c>, and the projectile override
    ///       multiplies <c>base.EffectiveRange</c>, so every ranged verb passes through
    ///       here exactly once.
    ///
    /// The funnel is the one that actually means "all ranged weapons", so that is what
    /// this patches.
    ///
    /// Scope guards, in order of how much they matter:
    ///
    ///   MELEE. <c>IsMeleeAttack</c> is <c>typeof(Verb_MeleeAttack).IsAssignableFrom(verbClass)</c>,
    ///   a type check rather than a range check, so extending range here can never
    ///   reclassify a melee verb or let a sword reach across the room.
    ///
    ///   WEAPONS ONLY. An ability, a psycast and a creature's innate spit all have a null
    ///   <c>EquipmentSource</c>. Requiring a ranged-weapon EquipmentSource keeps this to
    ///   the thing the player actually equipped, and keeps turrets out (their caster is a
    ///   Building, not a Pawn).
    ///
    ///   WEATHER. Vanilla clamps range to <c>CurWeatherMaxRangeCap</c> in fog, and a
    ///   postfix multiplying the clamped value would quietly hand DEX pawns the ability to
    ///   shoot through weather nobody else can see through. The cap is re-applied after
    ///   the multiply, with the same <c>CompUniqueWeapon</c> exemption vanilla uses.
    ///
    /// On magnitude: hit chance is <c>Mathf.Pow(ShootingAccuracyPawn, distance)</c>, so
    /// accuracy decays exponentially with distance and long shots pay for themselves. That
    /// is why this can be a multiplier at all rather than a flat cell bonus. It is still
    /// soft-capped at 2x, because range compounds with the shooting accuracy DEX already
    /// grants: a high-DEX pawn both reaches further and keeps more of its hit chance out
    /// there, and outranging everything is the one way this stops being a fight.
    /// </summary>
    [HarmonyPatch(typeof(VerbProperties), nameof(VerbProperties.AdjustedRange))]
    public static class Patch_IsekaiRangedRange
    {
        /// <summary>Soft ceiling on the range multiplier. See SoftCap below.</summary>
        private const float RangeMultiplierCap = 2f;

        static void Postfix(VerbProperties __instance, Verb ownerVerb, Thing attacker, ref float __result)
        {
            try
            {
                if (__instance == null || __result <= 0f) return;

                // Melee verbs keep vanilla reach. Type check, not a range check.
                if (__instance.IsMeleeAttack) return;

                // Equipped ranged weapons only: no abilities, no innate verbs, no turrets.
                ThingWithComps eq = ownerVerb?.EquipmentSource;
                if (eq?.def == null || !eq.def.IsRangedWeapon) return;

                if (!(attacker is Pawn pawn) || pawn.Dead || pawn.Destroyed) return;

                IsekaiComponent comp = IsekaiComponent.GetCached(pawn);
                if (comp?.stats == null) return;

                // Same DEX the other DEX bonuses read, trait effectiveness included, so the
                // number a player sees on the character sheet is the number driving this.
                float dex = comp.stats.dexterity;
                float traitMult = IsekaiTraitHelper.GetStatEffectiveness(pawn, IsekaiStatType.Dexterity, comp.currentLevel);
                if (traitMult != 1f) dex = 5f + (dex - 5f) * traitMult;

                float mult = 1f + (dex - 5f) * IsekaiLevelingSettings.DEX_RangedRange;
                if (float.IsNaN(mult) || float.IsInfinity(mult)) return;

                mult = SoftCap(mult, 1f, RangeMultiplierCap);
                if (mult <= 1f) return;

                float extended = __result * mult;

                // Re-apply vanilla's weather clamp so fog still limits everyone.
                Map map = pawn.MapHeld;
                if (map?.weatherManager != null)
                {
                    float weatherCap = map.weatherManager.CurWeatherMaxRangeCap;
                    if (weatherCap >= 0f)
                    {
                        CompUniqueWeapon unique = eq.TryGetComp<CompUniqueWeapon>();
                        if (unique == null || !unique.IgnoreAccuracyMaluses)
                            extended = Mathf.Min(extended, weatherCap);
                    }
                }

                __result = extended;
            }
            catch
            {
                // A thrown postfix here would break every shot on the map. Leave vanilla range.
            }
        }

        /// <summary>
        /// Mirror of StatPart_IsekaiBase.SoftCap, which is protected and so not reachable
        /// from a Harmony patch. Below <paramref name="cap"/> nothing changes; above it
        /// gains continue but shrink logarithmically rather than stopping dead, so DEX
        /// never reads as broken at high level. Continuous with slope 1 at the knee.
        /// </summary>
        private static float SoftCap(float value, float min, float cap)
        {
            if (value < min) return min;
            if (value <= cap) return value;
            float softness = Mathf.Max(0.5f, cap * 0.5f);
            return cap + softness * Mathf.Log(1f + (value - cap) / softness);
        }
    }
}
