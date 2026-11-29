using HarmonyLib;
using RimWorld;
using Verse;

namespace VoidEvents
{
    /// <summary>Monster meat carries the N-4 virus: eating it, raw, cooked or straight off the corpse, builds the N-4 infection.</summary>
    public static class N4Taint
    {
        private static bool IsMutantMeat(ThingDef def) => def != null && def.IsMeat && def.ingestible?.sourceDef?.thingClass == typeof(Mutant);

        /// <summary>How tainted a food thing is: 1 for raw monster meat or a monster corpse, less for meals cooked with it, 0 for anything else.</summary>
        public static float TaintOf(Thing food, float cookedFactor)
        {
            if (food == null)
            {
                return 0f;
            }
            if (IsMutantMeat(food.def))
            {
                return 1f;
            }
            if (food is Corpse corpse)
            {
                return corpse.InnerPawn?.def?.thingClass == typeof(Mutant) ? 1f : 0f;
            }
            var ingredients = food.TryGetComp<CompIngredients>()?.ingredients;
            if (ingredients == null || ingredients.Count == 0)
            {
                return 0f;
            }
            int tainted = 0;
            for (int i = 0; i < ingredients.Count; i++)
            {
                if (IsMutantMeat(ingredients[i]))
                {
                    tainted++;
                }
            }
            return tainted == 0 ? 0f : cookedFactor * tainted / ingredients.Count;
        }

        public static bool CanBeInfected(Pawn pawn)
        {
            return pawn != null && !(pawn is Mutant) && pawn.health?.hediffSet != null
                && pawn.RaceProps.IsFlesh && !pawn.RaceProps.IsMechanoid;
        }

        public static void Infect(Pawn pawn, float severity)
        {
            var def = VoidDefOf.RH_N4Infection;
            if (def == null || severity <= 0f || !CanBeInfected(pawn))
            {
                return;
            }
            var comp = def.CompProps<HediffCompProperties_N4Infection>();
            if (comp?.protectiveHediffs != null)
            {
                for (int i = 0; i < comp.protectiveHediffs.Count; i++)
                {
                    if (comp.protectiveHediffs[i] != null && pawn.health.hediffSet.HasHediff(comp.protectiveHediffs[i]))
                    {
                        return;
                    }
                }
            }
            bool first = !pawn.health.hediffSet.HasHediff(def);
            var hediff = pawn.health.GetOrAddHediff(def);
            hediff.Severity += severity;
            if (first && pawn.Spawned && (pawn.Faction == Faction.OfPlayer || pawn.IsPrisonerOfColony))
            {
                Messages.Message("Void_N4Infected".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeHealthEvent);
            }
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.Ingested))]
    public static class Thing_Ingested_N4Taint_Patch
    {
        public static void Postfix(Thing __instance, Pawn ingester, float __result)
        {
            if (__result <= 0f || ingester == null || !N4Taint.CanBeInfected(ingester) || VoidDefOf.RH_N4Infection == null)
            {
                return;
            }
            var props = VoidDefOf.RH_N4Infection.CompProps<HediffCompProperties_N4Infection>();
            if (props == null)
            {
                return;
            }
            float taint = N4Taint.TaintOf(__instance, props.cookedFactor);
            if (taint > 0f)
            {
                N4Taint.Infect(ingester, __result * taint * props.severityPerNutrition);
            }
        }
    }
}
