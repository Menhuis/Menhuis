using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using static RimWorld.FoodUtility;

namespace VoidEvents
{
    /// <summary>V.O.I.D. / horde monsters only show up in manhunter events when their faction exists and the option is on.</summary>
    [HarmonyPatch(typeof(AggressiveAnimalIncidentUtility), nameof(AggressiveAnimalIncidentUtility.CanArriveManhunter))]
    public static class AggressiveAnimalIncidentUtility_CanArriveManhunter_Patch
    {
        public static void Postfix(ref bool __result, PawnKindDef kind)
        {
            FactionDef factionDef = kind.defaultFactionDef;
            if (factionDef == null || (factionDef != VoidDefOf.RH_VOID && factionDef != VoidDefOf.RH2_Nerotonin4_Horde))
            {
                return;
            }
            Faction faction = Find.FactionManager.FirstFactionOfDef(factionDef);
            if (faction == null || faction.defeated || !VoidSettings.IncludeN7MonstersInManhunterEvents)
            {
                __result = false;
            }
        }
    }

    /// <summary>The mod's monster bodies count as animals (taming, manhunter, butchering...).</summary>
    [HarmonyPatch(typeof(RaceProperties), "Animal", MethodType.Getter)]
    public static class RaceProperties_Animal_Patch
    {
        public static readonly HashSet<BodyDef> rhBodies = new HashSet<BodyDef>();

        public static void Postfix(RaceProperties __instance, ref bool __result)
        {
            if (!__result && rhBodies.Contains(__instance.body))
            {
                __result = true;
            }
        }
    }

    /// <summary>Eating mutant meat gives its own thoughts instead of the vanilla food thoughts.</summary>
    [HarmonyPatch(typeof(FoodUtility), "ThoughtsFromIngesting")]
    internal static class ThoughtsFromIngesting_Patch
    {
        private static readonly List<ThoughtDef> ingestThoughts = new List<ThoughtDef>();

        public static bool Prefix(ref List<ThoughtFromIngesting> __result, Pawn ingester, Thing foodSource, ThingDef foodDef)
        {
            var traits = ingester?.story?.traits;
            if (traits == null || traits.HasTrait(VoidDefOf.Cannibal) || !IsMutantSource(foodSource, foodDef))
            {
                return true;
            }

            List<ThoughtDef> thoughts = ThoughtsFromIngestingMutant(ingester, foodSource, foodDef);
            __result = new List<ThoughtFromIngesting>(thoughts.Count);
            foreach (ThoughtDef thought in thoughts)
            {
                __result.Add(new ThoughtFromIngesting { thought = thought, fromPrecept = null });
            }
            return false;
        }

        private static bool IsMutantMeat(ThingDef def) => def.IsMeat && def.ingestible?.sourceDef?.thingClass == typeof(Mutant);

        private static bool IsMutantSource(Thing foodSource, ThingDef foodDef)
        {
            if (foodDef.IsMeat && foodSource.def?.ingestible?.sourceDef?.thingClass == typeof(Mutant))
            {
                return true;
            }
            if (foodSource is Corpse corpse && corpse.InnerPawn?.def?.thingClass == typeof(Mutant))
            {
                return true;
            }
            var ingredients = foodSource.TryGetComp<CompIngredients>()?.ingredients;
            if (ingredients != null)
            {
                for (int i = 0; i < ingredients.Count; i++)
                {
                    if (IsMutantMeat(ingredients[i]))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static List<ThoughtDef> ThoughtsFromIngestingMutant(Pawn ingester, Thing foodSource, ThingDef foodDef)
        {
            ingestThoughts.Clear();
            if (ingester.needs?.mood == null)
            {
                return ingestThoughts;
            }
            if (!ingester.story.traits.HasTrait(TraitDefOf.Ascetic) && foodDef.ingestible.tasteThought != null)
            {
                if (foodDef.IsMeat && foodSource.def?.ingestible?.sourceDef?.thingClass == typeof(Mutant))
                {
                    ingestThoughts.Add(VoidDefOf.Void_AteMutantMeat);
                }
                else if (foodSource is Corpse corpse && corpse.InnerPawn.def.thingClass == typeof(Mutant))
                {
                    ingestThoughts.Add(VoidDefOf.Void_AteMutantCorpse);
                }
            }

            var ingredients = foodSource.TryGetComp<CompIngredients>()?.ingredients;
            if (ingredients != null)
            {
                for (int i = 0; i < ingredients.Count; i++)
                {
                    AddIngestThoughtsFromIngredient(ingredients[i], ingester);
                }
            }

            if (foodDef.ingestible.specialThoughtDirect != null)
            {
                ingestThoughts.Add(foodDef.ingestible.specialThoughtDirect);
            }
            if (foodSource.IsNotFresh())
            {
                ingestThoughts.Add(ThoughtDefOf.AteRottenFood);
            }
            if (ModsConfig.RoyaltyActive && FoodUtility.InappropriateForTitle(foodDef, ingester, allowIfStarving: false))
            {
                ingestThoughts.Add(ThoughtDefOf.AteFoodInappropriateForTitle);
            }
            return ingestThoughts;
        }

        private static void AddIngestThoughtsFromIngredient(ThingDef ingredient, Pawn ingester)
        {
            if (ingredient.ingestible == null)
            {
                return;
            }
            if (ingester.RaceProps.Humanlike && ingredient.ingestible.sourceDef?.thingClass == typeof(Mutant))
            {
                ingestThoughts.Add(VoidDefOf.Void_AteMutantMeat);
            }
            else if (ingredient.ingestible.specialThoughtAsIngredient != null)
            {
                ingestThoughts.Add(ingredient.ingestible.specialThoughtAsIngredient);
            }
        }
    }

    /// <summary>Turrets cannot pick a Stalker as a target.</summary>
    [HarmonyPatch(typeof(Verb), "TryFindShootLineFromTo")]
    public static class Verb_TryFindShootLineFromTo_Patch
    {
        public static void Postfix(Verb __instance, ref bool __result, LocalTargetInfo targ)
        {
            if (__result && __instance.caster is Building_Turret && targ.Pawn?.kindDef == VoidDefOf.RH_DF2_Stalker)
            {
                __result = false;
            }
        }
    }

    /// <summary>Stalkers open doors.</summary>
    [HarmonyPatch(typeof(Building_Door), "PawnCanOpen")]
    public static class Building_Door_Patch
    {
        public static void Postfix(ref bool __result, Pawn p)
        {
            if (!__result && p.kindDef == VoidDefOf.RH_DF2_Stalker)
            {
                __result = true;
            }
        }
    }

    /// <summary>Swallowed items drop out of a monster when it dies.</summary>
    [HarmonyPatch(typeof(Pawn), "Kill")]
    public static class Pawn_Kill_Patch
    {
        public static void Postfix(Pawn __instance)
        {
            if (!__instance.Dead)
            {
                return;
            }
            var comp = __instance.GetComp<CompSwallowedItems>();
            Map map = __instance.MapHeld;
            if (comp != null && map != null)
            {
                comp.ReleaseSwallowedItems(map);
            }
        }
    }

    /// <summary>The Nerotonin-4 horde and the Zombies faction (another mod) do not fight each other.</summary>
    [HarmonyPatch(typeof(FactionUtility), "HostileTo")]
    public static class FactionUtility_HostileTo_Patch
    {
        private static FactionDef zombies;
        private static bool zombiesResolved;

        public static void Postfix(ref bool __result, Faction fac, Faction other)
        {
            if (!__result)
            {
                return;
            }
            if (!zombiesResolved)
            {
                zombies = DefDatabase<FactionDef>.GetNamedSilentFail("Zombies");
                zombiesResolved = true;
            }
            if (zombies == null)
            {
                return;
            }
            FactionDef a = fac?.def;
            FactionDef b = other?.def;
            if ((a == VoidDefOf.RH2_Nerotonin4_Horde && b == zombies) || (b == VoidDefOf.RH2_Nerotonin4_Horde && a == zombies))
            {
                __result = false;
            }
        }
    }
}
