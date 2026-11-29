using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    /// <summary>
    /// Vanilla draws a new pawn's age from RaceProperties.ageGenerationCurve and rejects results outside the pawn
    /// kind's min/max generation age. The human curve ends at 100, so kinds with a maximum age above that (300 for
    /// V.O.I.D. members, 1200 for the Big Brother kinds) could never actually roll an age above 100.
    /// This builds a copy of the race curve with a tapering tail up to the kind's maximum age.
    /// </summary>
    public static class OldAgeCurve
    {
        private class Entry
        {
            public SimpleCurve source;
            public SimpleCurve result; // null = nothing to extend for this kind
        }

        private static readonly Dictionary<PawnKindDef, Entry> cache = new Dictionary<PawnKindDef, Entry>();

        /// <summary>The curve to use when generating a pawn of this kind, or null to keep the race's own curve.</summary>
        public static SimpleCurve GetExtended(SimpleCurve raceCurve, PawnKindDef kind)
        {
            if (raceCurve == null || kind == null)
            {
                return null;
            }
            if (cache.TryGetValue(kind, out Entry entry) && entry.source == raceCurve)
            {
                return entry.result;
            }
            entry = new Entry { source = raceCurve, result = Build(raceCurve, kind) };
            cache[kind] = entry;
            return entry.result;
        }

        private static SimpleCurve Build(SimpleCurve source, PawnKindDef kind)
        {
            var extension = kind.GetModExtension<PawnKindLongevity>();
            // Opt in: the kind carries the extension, or it ships with this mod. Other mods' kinds stay vanilla.
            if (extension == null && kind.modContentPack != VoidMod.modPack)
            {
                return null;
            }
            float share = Mathf.Clamp(extension?.oldAgeShare ?? 0.25f, 0f, 0.9f);
            if (share <= 0f)
            {
                return null;
            }

            var points = source.Points;
            if (points.Count < 2)
            {
                return null;
            }
            float curveEnd = points[points.Count - 1].x;
            float maxAge = kind.maxGenerationAge;
            if (maxAge <= curveEnd + 1f)
            {
                return null;
            }
            float minAge = Mathf.Max(0f, kind.minGenerationAge);

            // Weight of the vanilla curve inside the age window the kind accepts.
            float vanillaMass = 0f;
            const float step = 0.25f;
            for (float age = minAge + step * 0.5f; age < curveEnd; age += step)
            {
                vanillaMass += source.Evaluate(age) * step;
            }

            // Size a triangle (full height right after the vanilla curve, zero at maxAge) so that the tail holds
            // `share` of the total weight. Without a vanilla window (kind starts past the curve) any height works.
            float tailMass = vanillaMass > 0f ? vanillaMass * share / (1f - share) : 1f;
            float tailHeight = 2f * tailMass / (maxAge - curveEnd);

            var curve = new SimpleCurve();
            for (int i = 0; i < points.Count; i++)
            {
                curve.Add(points[i].x, points[i].y, false);
            }
            curve.Add(curveEnd + 0.01f, tailHeight, false);
            curve.Add(maxAge, 0f, false);
            curve.SortPoints();
            return curve;
        }
    }
}
