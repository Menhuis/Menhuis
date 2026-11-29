using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// Patches Trait.get_LabelCap to wrap isekai trait labels in rich text color tags.
    /// RimWorld's Widgets.Label uses Unity GUI.Label with GUIStyle that supports rich text,
    /// so <color=#RRGGBB>label</color> tags produce colored trait names in the character card.
    /// </summary>
    [HarmonyPatch]
    public static class TraitColorPatch
    {
        /// <summary>Every generated build-title TraitDef shares this defName prefix.</summary>
        public const string TitleTraitPrefix = "Isekai_Title_";

        // Color hex codes by trait category
        private const string Gold   = "#FFD919";   // Archetype + Rank S/SS/SSS
        private const string Purple = "#B266FF";   // Rare traits + Rank A
        private const string Green  = "#66E666";   // Uncommon traits + Rank C
        private const string Blue   = "#66B3FF";   // Rank B
        private const string Gray   = "#999999";   // Rank F/E
        private const string Red    = "#E65959";   // Negative/Curse traits
        private const string Pink   = "#FF7ADB";   // Rank Nation (matches the Nation gate accent)

        private static readonly Dictionary<string, string> traitColors = new Dictionary<string, string>
        {
            // === Ascension (Gold) ===
            // Gold is this mod's top tier — the archetypes and ranks S/SS/SSS
            // wear it — and godhood is the ceiling above all of them, so it
            // takes the same colour rather than inventing a brighter one.
            //
            // The DEF lives in the Isekai Dungeons add-on, not here. That is
            // fine and needs no guard: this is a defName lookup, so with the
            // add-on absent the key is simply never queried. Referencing the
            // const rather than the literal keeps the name linked at compile
            // time to the same string GetIsekaiTraits and the tower's grant
            // call use.
            { IsekaiTraitHelper.Godhood, Gold },

            // === Archetype Traits (Gold) ===
            { "Isekai_Protagonist",      Gold },
            { "Isekai_Antagonist",       Gold },
            { "Isekai_Reincarnated",     Gold },
            { "Isekai_Regressor",        Gold },
            { "Isekai_SummonedHero",     Gold },

            // === Rare/Powerful Traits (Purple) ===
            { "Isekai_Prodigy",          Purple },
            { "Isekai_AwakenedPotential", Purple },
            { "Isekai_Genius",           Purple },
            { "Isekai_Undying",          Purple },
            { "Isekai_PowerSpike",       Purple },

            // === Growth Traits (Green) ===
            { "Isekai_NaturalTalent",    Green },
            { "Isekai_LateBloomer",      Green },
            { "Isekai_QuickLearner",     Green },
            { "Isekai_SlowGrind",        Green },
            { "Isekai_BattleManiac",     Green },

            // === Combat Traits (Green) ===
            { "Isekai_BerserkerBlood",   Green },
            { "Isekai_IronWill",         Green },
            { "Isekai_GlassCannon",      Green },
            { "Isekai_Fortress",         Green },
            { "Isekai_ShadowStep",       Green },
            { "Isekai_PredatorInstinct", Green },

            // === Utility Traits (Green) ===
            { "Isekai_MerchantEye",      Green },
            { "Isekai_CraftsmanSoul",    Green },
            { "Isekai_BeastWhisperer",   Green },
            { "Isekai_HealerTouch",      Green },
            { "Isekai_Lucky",            Green },

            // === Negative/Curse Traits (Red) ===
            { "Isekai_CursedLuck",       Red },
            { "Isekai_SystemGlitch",     Red },
            { "Isekai_HollowCore",       Red },
            { "Isekai_FragileVessel",    Red },
            { "Isekai_EchoOfDefeat",     Red },
            { "Isekai_SealedPower",      Red },

            // === Rank Traits ===
            { "Isekai_Rank_F",           Gray },
            { "Isekai_Rank_E",           Gray },
            // Rank D = default white (not in dictionary)
            { "Isekai_Rank_C",           Green },
            { "Isekai_Rank_B",           Blue },
            { "Isekai_Rank_A",           Purple },
            { "Isekai_Rank_S",           Gold },
            { "Isekai_Rank_SS",          Gold },
            { "Isekai_Rank_SSS",         Gold },
            { "Isekai_Rank_Nation",      Pink },

            // Stat Affinity traits (Mighty, Agile, Resilient, Brilliant, Enlightened, SilverTongue)
            // intentionally omitted — remain default white
        };

        static MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(Trait), nameof(Trait.LabelCap));
        }

        [HarmonyPostfix]
        public static void Postfix(Trait __instance, ref string __result)
        {
            if (__instance?.def == null || __result == null)
                return;
            
            // Check if trait colors are enabled in settings
            if (IsekaiMod.Settings != null && !IsekaiMod.Settings.EnableTraitColors)
                return;

            // Build titles colour by TIER rather than by defName, so one ramp covers all
            // 154 of them instead of 154 dictionary entries. The ramp warms from stone to
            // gold rather than running through hues, and God lands on the same #FFD919 the
            // rest of the mod uses for its top tier.
            if (__instance.def.defName.StartsWith(TitleTraitPrefix))
            {
                __result = "<color=" + IsekaiBuildTitles.ColorFor((TitleTier)__instance.Degree)
                         + ">" + __result + "</color>";
                return;
            }

            if (traitColors.TryGetValue(__instance.def.defName, out string hex))
            {
                __result = "<color=" + hex + ">" + __result + "</color>";
            }
        }
    }
}
