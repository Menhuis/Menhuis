using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Replaces vanilla settlement scatter for the Adventurer's Guild faction.
    ///
    /// We hook GenStep_Settlement.ScatterAt — the per-settlement placement method
    /// declared on GenStep_Settlement itself — rather than the inherited Generate
    /// (which lives on GenStep_Scatterer and would catch every other scatter
    /// genstep too). On guild maps we run our custom T-shape hall builder and
    /// skip the vanilla scatter; on every other map we fall through.
    ///
    /// All other gensteps — terrain, rocks, plants, animals, roads, geysers —
    /// keep running normally, so the surrounding map looks natural.
    /// </summary>
    [HarmonyPatch(typeof(GenStep_Settlement), "ScatterAt")]
    public static class Patch_GenStep_Settlement_GuildHall
    {
        [HarmonyPrefix]
        public static bool Prefix(Map map)
        {
            try
            {
                if (map == null) return true;
                var faction = map.ParentFaction;
                if (faction?.def?.defName != GuildRosterWorldComponent.GuildFactionDefName)
                    return true; // not us — let vanilla handle it

                Log.Message($"{GuildFactionMod.LogPrefix} Generating custom Guild Hall on settlement map.");
                GuildHallBuilder.Build(map, faction);
                return false; // skip vanilla scattered-village generator
            }
            catch (Exception ex)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} GuildHall ScatterAt failed, falling back to vanilla: {ex}");
                return true;
            }
        }
    }
}
