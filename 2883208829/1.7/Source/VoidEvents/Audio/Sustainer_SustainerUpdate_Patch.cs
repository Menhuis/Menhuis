using HarmonyLib;
using Verse;
using Verse.Sound;

namespace VoidEvents
{
    /// <summary>
    /// While a hostile Stalker is on the map the rest of the map's sustained ambience stops being updated (the
    /// original mod behaviour, now optional). Sustainers that already ended are always let through so they can
    /// fade out and be cleaned up, and a tamed Stalker no longer triggers this at all.
    /// </summary>
    [HarmonyPatch(typeof(Sustainer), nameof(Sustainer.SustainerUpdate))]
    public static class Sustainer_SustainerUpdate_Patch
    {
        public static bool Prefix(Sustainer __instance)
        {
            if (!VoidSettings.SilenceAmbienceNearHostileStalker || __instance.Ended)
            {
                return true;
            }
            Map map = Find.CurrentMap;
            if (map == null || !StalkerAudio.HostileStalkerPresent(map))
            {
                return true;
            }
            return StalkerAudio.IsStalkerSound(__instance.def);
        }
    }
}
