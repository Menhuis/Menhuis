using System.Collections.Generic;
using Verse;

namespace VoidEvents
{
    /// <summary>
    /// Single source of truth for "how long is this pawn expected to live". Vanilla only knows the race value;
    /// V.O.I.D. adds hediffs (serum, voidtech heart) and pawn kinds that stretch it.
    /// </summary>
    public static class LifeExpectancyUtil
    {
        private static Dictionary<HediffDef, float> hediffOverrides;
        private static Dictionary<PawnKindDef, float> kindOverrides;

        private static bool EnsureInitialized()
        {
            if (hediffOverrides != null)
            {
                return true;
            }
            var hediffDefs = DefDatabase<HediffDef>.AllDefsListForReading;
            if (hediffDefs.Count == 0)
            {
                return false; // defs not loaded yet: behave like vanilla
            }

            var kinds = new Dictionary<PawnKindDef, float>();
            var kindDefs = DefDatabase<PawnKindDef>.AllDefsListForReading;
            for (int i = 0; i < kindDefs.Count; i++)
            {
                var extension = kindDefs[i].GetModExtension<PawnKindLongevity>();
                if (extension != null && extension.lifeExpectancy > 0f)
                {
                    kinds[kindDefs[i]] = extension.lifeExpectancy;
                }
            }

            var hediffs = new Dictionary<HediffDef, float>();
            for (int i = 0; i < hediffDefs.Count; i++)
            {
                var comps = hediffDefs[i].comps;
                if (comps == null)
                {
                    continue;
                }
                for (int j = 0; j < comps.Count; j++)
                {
                    if (comps[j] is HediffCompProperties_LifeExpectancy props)
                    {
                        hediffs[hediffDefs[i]] = props.lifeExpectancy;
                        break;
                    }
                }
            }

            kindOverrides = kinds;
            hediffOverrides = hediffs;
            return true;
        }

        /// <summary>
        /// Effective life expectancy of the pawn. The highest value from its hediffs and its pawn kind wins
        /// (a pawn with both the serum and a voidtech heart gets the heart's value, not whichever hediff
        /// happened to be listed first); without any override the race value is returned.
        /// </summary>
        public static float Get(Pawn pawn)
        {
            float vanilla = pawn.def.race.lifeExpectancy;
            if (!EnsureInitialized())
            {
                return vanilla;
            }

            float best = 0f;
            var kind = pawn.kindDef;
            if (kind != null && kindOverrides.Count > 0 && kindOverrides.TryGetValue(kind, out float kindValue))
            {
                best = kindValue;
            }

            var hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs != null && hediffOverrides.Count > 0)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (hediffOverrides.TryGetValue(hediffs[i].def, out float hediffValue) && hediffValue > best)
                    {
                        best = hediffValue;
                    }
                }
            }
            return best > 0f ? best : vanilla;
        }

        /// <summary>
        /// For vanilla code that reads RaceProperties.lifeExpectancy from somewhere we cannot hand a pawn to
        /// (compiler generated iterators, the stats window). Temporarily writes the pawn's value into the race and
        /// returns the value to restore, or NaN when nothing was changed. Always pair with <see cref="EndOverride"/>
        /// in a finally block.
        /// </summary>
        public static float BeginOverride(Pawn pawn)
        {
            var race = pawn.def.race;
            float current = race.lifeExpectancy;
            float wanted = Get(pawn);
            if (current == wanted)
            {
                return float.NaN;
            }
            race.lifeExpectancy = wanted;
            return current;
        }

        public static void EndOverride(Pawn pawn, float saved)
        {
            if (!float.IsNaN(saved))
            {
                pawn.def.race.lifeExpectancy = saved;
            }
        }
    }
}
