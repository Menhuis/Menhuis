using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace VoidEvents
{
    /// <summary>
    /// V.O.I.D. bases shoot down incoming nukes and missiles from other mods (Rimatomics ICBMs, Vanilla Factions
    /// Expanded - Mechanoids missiles). Both mods keep the target in a field called destinationTile.
    /// </summary>
    internal static class NukeInterception
    {
        public static bool TryIntercept(WorldObject missile)
        {
            object destination = Traverse.Create(missile).Field("destinationTile").GetValue();
            // Depending on the game version the field is an int or a PlanetTile.
            PlanetTile tile = destination is PlanetTile planetTile ? planetTile : destination is int id ? (PlanetTile)id : PlanetTile.Invalid;
            if (!tile.Valid)
            {
                return false;
            }
            foreach (var worldObject in Find.WorldObjects.ObjectsAt(tile))
            {
                if ((worldObject is Settlement settlement && settlement.Faction?.def == VoidDefOf.RH_VOID) || worldObject is VoidCamp)
                {
                    Messages.Message("Void.NukeIntercepted".Translate(), worldObject, MessageTypeDefOf.CautionInput);
                    return true;
                }
            }
            return false;
        }

        public static MethodBase FindMethod(string typeName, string methodName)
        {
            var type = AccessTools.TypeByName(typeName);
            return type == null ? null : AccessTools.Method(type, methodName);
        }
    }

    [HarmonyPatch]
    public static class RimatomicPatch
    {
        private static MethodBase target;

        [HarmonyPrepare]
        public static bool Prepare() => (target = NukeInterception.FindMethod("Rimatomics.WorldObject_ICBMfission", "NukemRico")) != null;

        [HarmonyTargetMethod]
        public static MethodBase GetMethod() => target;

        public static bool Prefix(WorldObject __instance) => !NukeInterception.TryIntercept(__instance);
    }

    [HarmonyPatch]
    public static class VFEMechPatch
    {
        private static MethodBase target;

        [HarmonyPrepare]
        public static bool Prepare() => (target = NukeInterception.FindMethod("VFEMech.TravelingMissile", "Arrived")) != null;

        [HarmonyTargetMethod]
        public static MethodBase GetMethod() => target;

        public static bool Prefix(WorldObject __instance)
        {
            if (!NukeInterception.TryIntercept(__instance))
            {
                return true;
            }
            __instance.Destroy();
            return false;
        }
    }
}
