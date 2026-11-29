using HarmonyLib;
using RimWorld;
using System;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    [HarmonyPatch(typeof(AgeInjuryUtility), "RandomHediffsToGainOnBirthday", new Type[] { typeof(Pawn), typeof(float) })]
    public static class AgeInjuryUtility_RandomHediffsToGainOnBirthday_Patch
    {
        public static float lifeExpectancy;
        public static void Prefix(Pawn pawn, float age)
        {
            lifeExpectancy = pawn.def.race.lifeExpectancy;
            if (pawn.TryGetChangedLifeExpectancy(out float newLifeExpectancy))
            {
                pawn.def.race.lifeExpectancy = newLifeExpectancy;
            }
        }
        public static void Postfix(Pawn pawn, float age)
        {
            pawn.def.race.lifeExpectancy = lifeExpectancy;
        }
    }

    [HarmonyPatch(typeof(AgeInjuryUtility), "GenerateRandomOldAgeInjuries")]
    public static class AgeInjuryUtility_GenerateRandomOldAgeInjuries_Patch
    {
        public static float lifeExpectancy;
        public static void Prefix(Pawn pawn)
        {
            lifeExpectancy = pawn.def.race.lifeExpectancy;
            if (pawn.TryGetChangedLifeExpectancy(out float newLifeExpectancy))
            {
                pawn.def.race.lifeExpectancy = newLifeExpectancy;
            }
        }
        public static void Postfix(Pawn pawn)
        {
            pawn.def.race.lifeExpectancy = lifeExpectancy;
        }
    }

    [HarmonyPatch(typeof(StatPart_Age), "AgeMultiplier")]
    public static class StatPart_Age_AgeMultiplier_Patch
    {
        public static float lifeExpectancy;
        public static void Prefix(Pawn pawn)
        {
            lifeExpectancy = pawn.def.race.lifeExpectancy;
            if (pawn.TryGetChangedLifeExpectancy(out float newLifeExpectancy))
            {
                pawn.def.race.lifeExpectancy = newLifeExpectancy;
            }
        }
        public static void Postfix(Pawn pawn)
        {
            pawn.def.race.lifeExpectancy = lifeExpectancy;
        }
    }

    [HarmonyPatch(typeof(HediffGiver_RandomAgeCurved), "OnIntervalPassed")]
    public static class HediffGiver_RandomAgeCurved_OnIntervalPassed_Patch
    {
        public static float lifeExpectancy;
        public static void Prefix(Pawn pawn)
        {
            lifeExpectancy = pawn.def.race.lifeExpectancy;
            if (pawn.TryGetChangedLifeExpectancy(out float newLifeExpectancy))
            {
                pawn.def.race.lifeExpectancy = newLifeExpectancy;
            }
        }
        public static void Postfix(Pawn pawn)
        {
            pawn.def.race.lifeExpectancy = lifeExpectancy;
        }
    }

    [HarmonyPatch(typeof(StatsReportUtility), "DrawStatsReport", new Type[] { typeof(Rect), typeof(Thing) })]
    public static class StatsReportUtility_DrawStatsReport_Patch
    {
        public static float lifeExpectancy;
        private static void Prefix(Rect rect, Thing thing)
        {
            if (thing is Pawn pawn)
            {
                lifeExpectancy = pawn.def.race.lifeExpectancy;
                if (pawn.TryGetChangedLifeExpectancy(out float newLifeExpectancy))
                {
                    pawn.def.race.lifeExpectancy = newLifeExpectancy;
                }
            }
        }

        private static void Postfix(Rect rect, Thing thing)
        {
            if (thing is Pawn pawn)
            {
                pawn.def.race.lifeExpectancy = lifeExpectancy;
            }
        }
    }
}