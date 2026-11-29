using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using Verse;

namespace VoidEvents
{
    [HarmonyPatch(typeof(ThingDefGenerator_Corpses), nameof(ThingDefGenerator_Corpses.ImpliedCorpseDefs))]
    public static class ThingDefGenerator_Corpses_ImpliedCorpseDefs_Patch
    {
        public static IEnumerable<ThingDef> Postfix(IEnumerable<ThingDef> __result)
        {
            foreach (var thingDef in __result)
            {
                if (typeof(Mutant).IsAssignableFrom(thingDef.ingestible.sourceDef.thingClass))
                {
                    thingDef.thingCategories.Add(VoidDefOf.VOID_Monsters);
                }
                yield return thingDef;
            }
        }
    }

    public class MeatExtension : DefModExtension
    {
        public GraphicData meatGraphicData;
    }

    [HarmonyPatch(typeof(ThingDefGenerator_Meat), nameof(ThingDefGenerator_Meat.ImpliedMeatDefs))]
    public static class ThingDefGenerator_Meat_ImpliedMeatDefs_Patch
    {
        public static IEnumerable<ThingDef> Postfix(IEnumerable<ThingDef> __result)
        {
            foreach (var thingDef in __result)
            {
                if (typeof(Mutant).IsAssignableFrom(thingDef.ingestible.sourceDef.thingClass))
                {
                    thingDef.thingCategories.Add(VoidDefOf.VOID_Monsters);
                }
                var meatExtension = thingDef.ingestible.sourceDef.GetModExtension<MeatExtension>();
                if (meatExtension != null)
                {
                    thingDef.graphicData = meatExtension.meatGraphicData;
                }
                yield return thingDef;
            }
        }
    }
}