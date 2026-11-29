using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VoidEvents
{
    /// <summary>
    /// Makes every age based vanilla calculation use <see cref="LifeExpectancyUtil.Get"/> and lets pawn generation
    /// roll ages beyond the end of the race's age curve.
    ///
    /// Vanilla reads RaceProperties.lifeExpectancy in a handful of places. Where a pawn is on the stack the read is
    /// rewritten by a transpiler (no shared state is touched, so it is safe in the hot stat code). The two places
    /// that cannot be rewritten that way (a compiler generated iterator and the info card) use a short, exception
    /// safe override instead.
    /// </summary>
    internal static class AgingPatches
    {
        private static readonly MethodInfo getRaceProps = AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.RaceProps));
        private static readonly FieldInfo lifeExpectancyField = AccessTools.Field(typeof(RaceProperties), nameof(RaceProperties.lifeExpectancy));
        private static readonly MethodInfo getLifeExpectancy = AccessTools.Method(typeof(LifeExpectancyUtil), nameof(LifeExpectancyUtil.Get));

        public static void Apply(Harmony harmony)
        {
            var transpiler = new HarmonyMethod(typeof(AgingPatches), nameof(ReplaceLifeExpectancyReads));

            // Everything that divides an age by the life expectancy.
            TryPatch(harmony, AccessTools.Method(typeof(HediffGiver_RandomAgeCurved), nameof(HediffGiver_RandomAgeCurved.OnIntervalPassed)), transpiler: transpiler);
            TryPatch(harmony, AccessTools.Method(typeof(StatPart_Age), "AgeMultiplier"), transpiler: transpiler);
            TryPatch(harmony, AccessTools.Method(typeof(StatPart_AgeOffset), "AgeOffset"), transpiler: transpiler);
            TryPatch(harmony, AccessTools.Method(typeof(AgeInjuryUtility), nameof(AgeInjuryUtility.GenerateRandomOldAgeInjuries)), transpiler: transpiler);
            TryPatch(harmony, AccessTools.Method(typeof(PawnRelationWorker_Sibling), "GenerateParentParams"), transpiler: transpiler);
            TryPatch(harmony, AccessTools.Method(typeof(Verse.AI.Group.PsychicRitualToil_Chronophagy), "ReverseAgePawn"), transpiler: transpiler);

            // Birthday ailments: the roll happens lazily inside a vanilla iterator that only knows the race.
            TryPatch(harmony, AccessTools.Method(typeof(AgeInjuryUtility), nameof(AgeInjuryUtility.RandomHediffsToGainOnBirthday), new[] { typeof(Pawn), typeof(float) }),
                postfix: new HarmonyMethod(typeof(AgingPatches), nameof(BirthdayPostfix)));

            // Info card shows the pawn's real life expectancy.
            TryPatch(harmony, AccessTools.Method(typeof(StatsReportUtility), nameof(StatsReportUtility.DrawStatsReport), new[] { typeof(UnityEngine.Rect), typeof(Thing) }),
                prefix: new HarmonyMethod(typeof(AgingPatches), nameof(StatsReportPrefix)),
                finalizer: new HarmonyMethod(typeof(AgingPatches), nameof(StatsReportFinalizer)));

            // Ages above the end of the race's age curve.
            TryPatch(harmony, AccessTools.Method(typeof(PawnGenerator), "GenerateRandomAge"),
                prefix: new HarmonyMethod(typeof(AgingPatches), nameof(GenerateRandomAgePrefix)),
                finalizer: new HarmonyMethod(typeof(AgingPatches), nameof(GenerateRandomAgeFinalizer)));
        }

        private static void TryPatch(Harmony harmony, MethodBase target, HarmonyMethod prefix = null, HarmonyMethod postfix = null,
            HarmonyMethod transpiler = null, HarmonyMethod finalizer = null)
        {
            if (target == null)
            {
                Log.Warning("[V.O.I.D.] An aging patch target was not found in this RimWorld version; that part of the long life support is inactive.");
                return;
            }
            try
            {
                harmony.Patch(target, prefix, postfix, transpiler, finalizer);
            }
            catch (Exception ex)
            {
                Log.Warning($"[V.O.I.D.] Could not patch {target.DeclaringType?.Name}.{target.Name}: {ex.Message}");
            }
        }

        /// <summary>pawn.RaceProps.lifeExpectancy  ->  LifeExpectancyUtil.Get(pawn)</summary>
        public static IEnumerable<CodeInstruction> ReplaceLifeExpectancyReads(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var codes = new List<CodeInstruction>(instructions);
            int replaced = 0;
            for (int i = 0; i < codes.Count - 1; i++)
            {
                if (codes[i].Calls(getRaceProps) && codes[i + 1].LoadsField(lifeExpectancyField))
                {
                    codes[i] = new CodeInstruction(OpCodes.Call, getLifeExpectancy) { labels = codes[i].labels, blocks = codes[i].blocks };
                    codes[i + 1] = new CodeInstruction(OpCodes.Nop) { labels = codes[i + 1].labels, blocks = codes[i + 1].blocks };
                    replaced++;
                }
            }
            if (replaced == 0)
            {
                Log.Warning($"[V.O.I.D.] Found no life expectancy read in {original.DeclaringType?.Name}.{original.Name}; long lived pawns may age like normal pawns there.");
            }
            return codes;
        }

        // ---- birthday ailments --------------------------------------------------------------------------------

        public static IEnumerable<HediffGiver_Birthday> BirthdayPostfix(IEnumerable<HediffGiver_Birthday> __result, Pawn pawn)
        {
            if (__result == null || pawn == null || LifeExpectancyUtil.Get(pawn) == pawn.def.race.lifeExpectancy)
            {
                return __result;
            }
            return BirthdayWithLifeExpectancy(__result, pawn);
        }

        private static IEnumerable<HediffGiver_Birthday> BirthdayWithLifeExpectancy(IEnumerable<HediffGiver_Birthday> source, Pawn pawn)
        {
            using (var enumerator = source.GetEnumerator())
            {
                while (true)
                {
                    bool hasNext;
                    float saved = LifeExpectancyUtil.BeginOverride(pawn);
                    try
                    {
                        hasNext = enumerator.MoveNext();
                    }
                    finally
                    {
                        LifeExpectancyUtil.EndOverride(pawn, saved);
                    }
                    if (!hasNext)
                    {
                        yield break;
                    }
                    yield return enumerator.Current;
                }
            }
        }

        // ---- info card ----------------------------------------------------------------------------------------

        public static void StatsReportPrefix(Thing thing, out float __state)
        {
            __state = float.NaN;
            if (thing is Pawn pawn)
            {
                __state = LifeExpectancyUtil.BeginOverride(pawn);
            }
        }

        public static Exception StatsReportFinalizer(Exception __exception, Thing thing, float __state)
        {
            if (thing is Pawn pawn)
            {
                LifeExpectancyUtil.EndOverride(pawn, __state);
            }
            return __exception;
        }

        // ---- pawn generation ----------------------------------------------------------------------------------

        public static void GenerateRandomAgePrefix(Pawn pawn, PawnGenerationRequest request, out SimpleCurve __state)
        {
            __state = null;
            var race = pawn?.def?.race;
            var curve = race?.ageGenerationCurve;
            if (curve == null)
            {
                return;
            }
            var extended = OldAgeCurve.GetExtended(curve, request.KindDef ?? pawn.kindDef);
            if (extended != null)
            {
                __state = curve;
                race.ageGenerationCurve = extended;
            }
        }

        public static Exception GenerateRandomAgeFinalizer(Exception __exception, Pawn pawn, SimpleCurve __state)
        {
            if (__state != null)
            {
                pawn.def.race.ageGenerationCurve = __state;
            }
            return __exception;
        }
    }
}
