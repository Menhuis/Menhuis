using HarmonyLib;
using RimWorld.Planet;

namespace IsekaiLeveling.Quests
{
    /// <summary>
    /// Keeps the duelling ground open while the champion is lying on it.
    ///
    /// The reported failure: the champion was knocked unconscious, the defeated-duel flow
    /// sent the challenger walking off the map, and with no hostiles left and no conscious
    /// player pawn, the map was folded up and the tracker's cleanup then destroyed the
    /// site, waypoint and all, with the champion still on the field.
    ///
    /// This postfix is the passive-removal half of the guard (the tracker's tick resets
    /// any forced-exit countdown as the active half): as long as a living champion, downed
    /// included, is physically held on the duel site's map, the site reports that its map
    /// must stay. The moment the champion is rescued, walks off, or dies, the guard stops
    /// holding and the normal HasMap-based cleanup proceeds exactly as before.
    /// </summary>
    [HarmonyPatch(typeof(Site), nameof(Site.ShouldRemoveMapNow))]
    public static class Patch_DuelSite_ShouldRemoveMapNow
    {
        [HarmonyPostfix]
        public static void Postfix(Site __instance, ref bool __result, ref bool alsoRemoveWorldObject)
        {
            if (!__result) return;
            try
            {
                var tracker = TitleDuelTracker.Get();
                if (tracker != null && tracker.IsChampionStrandedOn(__instance))
                {
                    __result = false;
                    alsoRemoveWorldObject = false;
                }
            }
            catch { }
        }
    }
}
