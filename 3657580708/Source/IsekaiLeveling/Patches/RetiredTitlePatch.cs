using System.Collections.Generic;
using System.Xml;
using HarmonyLib;
using RimWorld;
using Verse;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// Loads build titles from saves written before the title ladder was rebuilt.
    ///
    /// Twenty title TraitDefs (Titan, Tempest, Rune, Fist and the rest) were merged away.
    /// They used to stay declared as "retired title" stubs, seven degrees each, purely so
    /// those saves loaded without errors, and every trait picker listed all of them:
    /// Character Editor showed a wall of red "retired title" entries.
    ///
    /// The stubs are gone. A save that still names one is pointed, as it loads, at a live
    /// title's vacant degree 0, which TitleTraits.xml keeps declared for old saves anyway
    /// and labels "retired title". IsekaiTitleApplier.RunOnGameLoad then replaces it with
    /// the pawn's real title on the same tick, exactly as it replaced the stubs: degree 0
    /// never matches a real tier, so Refresh always swaps it out. Without this the trait
    /// would fail to resolve and RimWorld would log two red errors per pawn and drop it.
    ///
    /// The rewrite happens on the save's XML node, before vanilla resolves the def, so
    /// nothing ever looks the retired name up.
    /// </summary>
    [HarmonyPatch(typeof(Trait), nameof(Trait.ExposeData))]
    public static class Patch_Trait_RetiredTitles
    {
        /// <summary>Any live title works: Refresh recomputes the real one from stats.</summary>
        private const string Placeholder = "Isekai_Title_Sword";

        private static readonly HashSet<string> Retired = new HashSet<string>
        {
            "Isekai_Title_Titan", "Isekai_Title_Tempest", "Isekai_Title_Rune", "Isekai_Title_Fist",
            "Isekai_Title_War", "Isekai_Title_Wind", "Isekai_Title_Ward", "Isekai_Title_Oath",
            "Isekai_Title_Bastion", "Isekai_Title_Bolt", "Isekai_Title_Hunt", "Isekai_Title_Shadow",
            "Isekai_Title_Truth", "Isekai_Title_Lore", "Isekai_Title_Faith", "Isekai_Title_Arrow",
            "Isekai_Title_Iron", "Isekai_Title_Origin", "Isekai_Title_Tank", "Isekai_Title_Spirit",
        };

        [HarmonyPrefix]
        public static void Prefix()
        {
            if (Scribe.mode != LoadSaveMode.LoadingVars) return;
            try
            {
                XmlNode node = Scribe.loader?.curXmlParent;
                XmlNode defNode = node?["def"];
                if (defNode == null || !Retired.Contains(defNode.InnerText.Trim())) return;

                defNode.InnerText = Placeholder;
                XmlNode degreeNode = node["degree"];
                if (degreeNode != null) node.RemoveChild(degreeNode);   // absent = degree 0
            }
            catch
            {
                // Worst case is vanilla's own handling of a missing def.
            }
        }
    }
}
