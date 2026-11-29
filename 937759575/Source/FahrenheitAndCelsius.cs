
using System;
using System.IO;
using System.Collections.Generic;
using Verse;
using Verse.Sound;
using RimWorld;
using HarmonyLib;
using System.Collections;
using System.Reflection.Emit;
using System.Reflection;
namespace FahrenheitAndCelcius
{
    [StaticConstructorOnStartup]
    public static class FahrenheitAndCelcius
    {
        static FahrenheitAndCelcius()
        {
            var harmony = new Harmony("FahrenheitAndCelsius");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
        }

        [HarmonyPatch(typeof(Verse.GenText), "ToStringTemperature")]
        public static class GenText_ToStringTemperature_Patch
        {
            [HarmonyPrefix]
            public static bool Prefix(ref string __result, ref float celsiusTemp, string format = "F1")
            {
                 float temp = GenTemperature.CelsiusTo(celsiusTemp, Prefs.TemperatureMode);
                switch (Prefs.TemperatureMode)
                {
                    case TemperatureDisplayMode.Celsius:
                        __result = temp.ToString(format) + "C [" + (temp * 1.8f + 32).ToString(format) + "F]";
                        break;
                    case TemperatureDisplayMode.Fahrenheit:
                        __result = temp.ToString(format) + "F [" + ((temp - 32) * (5.0 / 9)).ToString(format) + "C]";
                        break;
                    case TemperatureDisplayMode.Kelvin:
                        __result = temp.ToString(format) + "K";
                        break;
                    default:
                        throw new InvalidOperationException();
                }
                return false;
            }
        }
        [HarmonyPatch(typeof(Verse.GenText), "ToStringTemperatureOffset")]
        public static class GenText_ToStringTemperatureOffset_Patch
        {
            [HarmonyPrefix]
            public static bool Prefix(ref string __result, ref float celsiusTemp, string format = "F1")
            {
                float temp = GenTemperature.CelsiusToOffset(celsiusTemp, Prefs.TemperatureMode);
                switch (Prefs.TemperatureMode)
                {
                    case TemperatureDisplayMode.Celsius:
                        __result = temp.ToString(format) + "C [" + (temp * 1.8f).ToString(format) + "F]";
                        break;
                    case TemperatureDisplayMode.Fahrenheit:
                        __result = temp.ToString(format) + "F [" + (temp / 1.8f).ToString(format) + "C]";
                        break;
                    case TemperatureDisplayMode.Kelvin:
                        __result = temp.ToString(format) + "K";
                        break;
                    default:
                        throw new InvalidOperationException();
                }
                return false;
            }
        }
    }
}
