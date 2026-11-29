using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace IsekaiLeveling.Compatibility
{
    /// <summary>
    /// Saint-and-above CASTER titles no longer knock themselves into a psychic coma by
    /// casting their biggest spells. Overheating neural heat still does everything it
    /// always did.
    ///
    /// WHY. VPE's ultimate psycasts (Neuroquake and kin) pay for themselves with a coma
    /// applied to the caster after the cast. Fair for a colonist; absurd for a Magic Saint,
    /// and quest-breaking in a title duel: a Nation-grade rival opens with his ultimate,
    /// comas HIMSELF, and being unconscious counts as defeat, handing the player a free
    /// win. A pawn whose title says they stand at the top of the casting art should not be
    /// flattened by their own signature move.
    ///
    /// WHERE THE LINE IS. VPE has exactly one path for the self-inflicted cast-aftermath
    /// coma: <c>AbilityExtension_PsychicComa.ApplyComa(Ability)</c>, reached from the
    /// ability's own Cast and from lingering-effect hediffs' PostRemoved, with no
    /// subclasses overriding it. Everything else that comas a pawn stays untouched by
    /// design: neural heat overload never routes through ApplyComa, the entropy-transfer
    /// coma only ever hits psylink-less TARGETS, and offensive coma abilities cast BY an
    /// enemy still land. So the immunity is precisely "your own spell's price", which is
    /// what was asked.
    ///
    /// WHO QUALIFIES. Tier Saint or higher, and the title's defining stats include INT or
    /// WIS (the two stats this mod maps to psycasting), or the balanced Origin line, which
    /// by definition carries both. So Magic, Spirit, Rune, Ward, Bolt, Truth, Lore, Fist,
    /// Oath, Hunt, Faith and Origin qualify; a Sword Saint eats his coma like anyone else.
    ///
    /// NPCs qualify the same way the player does. The duel rival wears a real title, so
    /// the free-win hole closes by the same rule that buffs the player's own casters.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_VPE_TitleComaImmunity
    {
        private static FieldInfo abilityPawnField;

        static bool Prepare()
        {
            if (!ModCompatibility.VanillaPsycastsExpandedActive) return false;
            var type = AccessTools.TypeByName("VanillaPsycastsExpanded.AbilityExtension_PsychicComa");
            if (type == null) return false;
            if (AccessTools.Method(type, "ApplyComa") == null) return false;

            var abilityType = AccessTools.TypeByName("VEF.Abilities.Ability")
                           ?? AccessTools.TypeByName("VFECore.Abilities.Ability");
            abilityPawnField = abilityType != null ? AccessTools.Field(abilityType, "pawn") : null;
            return abilityPawnField != null;
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                AccessTools.TypeByName("VanillaPsycastsExpanded.AbilityExtension_PsychicComa"),
                "ApplyComa");
        }

        /// <summary>Skips the coma entirely for qualifying titles; original runs otherwise.</summary>
        [HarmonyPrefix]
        public static bool Prefix(object ability)
        {
            try
            {
                if (ability == null) return true;
                if (!(abilityPawnField?.GetValue(ability) is Pawn pawn)) return true;
                if (!IsComaImmuneCaster(pawn)) return true;

                // Visible feedback, or the ability reads as bugged: the tooltip promised a
                // coma and none came.
                if (pawn.Spawned && pawn.Map != null)
                    MoteMaker.ThrowText(pawn.DrawPos, pawn.Map,
                        "Isekai_TitleComaResisted".Translate(), new UnityEngine.Color(1f, 0.85f, 0.3f));
                return false;
            }
            catch
            {
                return true;   // any doubt: let VPE do what VPE does
            }
        }

        /// <summary>
        /// Saint+ and the title's defining stats include INT or WIS, or it is Origin.
        /// Read off the trait, so it costs a trait-list walk and no classification.
        /// </summary>
        public static bool IsComaImmuneCaster(Pawn pawn)
        {
            if (!TitleRead.TryGet(pawn, out string arcId, out TitleTier tier)) return false;
            if (tier < IsekaiBuildTitles.FirstDisciplineTier) return false;

            var arc = IsekaiBuildTitles.ById(arcId);
            if (arc == null) return false;

            // Involves, not primary: a Warmage leads on STR and a Stormcaller on DEX, but
            // both are casters by their second half and both earn this.
            return arc.Involves(IsekaiStatType.Intelligence)
                || arc.Involves(IsekaiStatType.Wisdom);
        }
    }
}
