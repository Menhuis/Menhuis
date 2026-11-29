using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using Verse;

namespace VoidEvents
{
    /// <summary>Monster corpses: listed under V.O.I.D. monsters, and made to rot, collapse and crumble on the monster's own schedule.</summary>
    [HarmonyPatch(typeof(ThingDefGenerator_Corpses), nameof(ThingDefGenerator_Corpses.ImpliedCorpseDefs))]
    public static class ThingDefGenerator_Corpses_ImpliedCorpseDefs_Patch
    {
        public static IEnumerable<ThingDef> Postfix(IEnumerable<ThingDef> __result)
        {
            foreach (var thingDef in __result)
            {
                var source = thingDef.ingestible?.sourceDef;
                if (source != null && typeof(Mutant).IsAssignableFrom(source.thingClass))
                {
                    thingDef.thingCategories.Add(VoidDefOf.VOID_Monsters);
                    SetUpDecay(thingDef, source.GetModExtension<MutantVisuals>() ?? new MutantVisuals());
                }
                yield return thingDef;
            }
        }

        private static void SetUpDecay(ThingDef corpseDef, MutantVisuals visuals)
        {
            var rot = corpseDef.GetCompProperties<CompProperties_Rottable>();
            if (rot == null)
            {
                rot = new CompProperties_Rottable();
                corpseDef.comps.Add(rot);
            }
            rot.daysToRotStart = visuals.rotStartDays;
            rot.daysToDessicated = visuals.dessicatedDays;
            rot.rotDestroys = false;

            if (corpseDef.GetCompProperties<CompProperties_MutantDecay>() == null)
            {
                corpseDef.comps.Add(new CompProperties_MutantDecay
                {
                    skeletonLingerTicks = (int)(visuals.skeletonLingerDays * GenDate.TicksPerDay)
                });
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
                var source = thingDef.ingestible?.sourceDef;
                if (source != null && typeof(Mutant).IsAssignableFrom(source.thingClass))
                {
                    thingDef.thingCategories.Add(VoidDefOf.VOID_Monsters);
                    thingDef.description = (thingDef.description + "\n\n" + "Void_TaintedMeatNote".Translate().Resolve()).Trim();
                }
                var meatExtension = source?.GetModExtension<MeatExtension>();
                if (meatExtension != null)
                {
                    thingDef.graphicData = meatExtension.meatGraphicData;
                }
                yield return thingDef;
            }
        }
    }
}
