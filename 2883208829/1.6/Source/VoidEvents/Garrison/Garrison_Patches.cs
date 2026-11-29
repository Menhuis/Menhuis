using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld.BaseGen;
using Verse;

namespace VoidEvents
{
    /// <summary>
    /// BaseGen drops a garrison pawn when the "pawn" symbol cannot find a free reachable cell. For V.O.I.D. pawns
    /// that have already been generated we place them ourselves instead of losing them.
    /// </summary>
    [HarmonyPatch(typeof(SymbolResolver_SinglePawn), nameof(SymbolResolver_SinglePawn.CanResolve))]
    public static class SymbolResolver_SinglePawn_CanResolve_Patch
    {
        public static void Postfix(bool __result, ResolveParams rp)
        {
            if (__result || !VoidSettings.EnsureBaseGarrison)
            {
                return;
            }
            Pawn pawn = rp.singlePawnToSpawn;
            if (pawn != null && !pawn.Spawned && !pawn.Destroyed && VoidGarrison.IsVoidFaction(pawn.Faction))
            {
                VoidGarrison.HandleUnplaced(rp);
            }
        }
    }

    /// <summary>
    /// Final garrison check once the map and Encounter Framework's base layout are complete. Runs after Encounter
    /// Framework's own postfix on the same method.
    /// </summary>
    [HarmonyPatch]
    public static class GetOrGenerateMapUtility_GetOrGenerateMap_Garrison_Patch
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var method in AccessTools.GetDeclaredMethods(typeof(GetOrGenerateMapUtility)))
            {
                var parameters = method.GetParameters();
                // The overload that does the work: (tile, size, suggestedMapParentDef, extraGenSteps, ...).
                if (method.Name == nameof(GetOrGenerateMapUtility.GetOrGenerateMap) && parameters.Length >= 3 && parameters[1].ParameterType == typeof(IntVec3))
                {
                    yield return method;
                }
            }
        }

        [HarmonyAfter("EncounterFramework.Mod")]
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Map __result)
        {
            if (__result != null)
            {
                VoidGarrison.FinishMap(__result);
            }
        }
    }
}
