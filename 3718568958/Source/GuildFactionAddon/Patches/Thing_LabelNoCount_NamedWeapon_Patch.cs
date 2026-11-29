using HarmonyLib;
using IsekaiLeveling.Forge;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Postfix on ThingWithComps.LabelNoCount that overrides the rendered name
    /// for any thing registered in NamedWeaponsRegistry. Preserves the
    /// CompForgeEnhancement "+N" refinement suffix so a registered "Excalibur"
    /// at +10 reads as "Excalibur +10" instead of "Long sword +10".
    ///
    /// Vanilla's LabelNoCount runs each ThingComp.TransformLabel in sequence,
    /// so by the time this postfix sees __result it already contains any
    /// suffix the forge comp appended. We strip-and-rebuild rather than
    /// regex-extract, since we have direct access to refinementLevel.
    /// </summary>
    [HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.LabelNoCount), MethodType.Getter)]
    public static class Thing_LabelNoCount_NamedWeapon_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(ThingWithComps __instance, ref string __result)
        {
            if (__instance == null) return;
            var registry = NamedWeaponsRegistry.Get();
            if (registry == null) return;
            if (!registry.TryGetName(__instance.thingIDNumber, out var customName)) return;

            string suffix = "";
            try
            {
                var forge = __instance.TryGetComp<CompForgeEnhancement>();
                if (forge != null && forge.refinementLevel > 0)
                    suffix = " +" + forge.refinementLevel;
            }
            catch { /* IsekaiLeveling forge comp missing — show plain custom name */ }

            __result = customName + suffix;
        }
    }
}
