using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace IsekaiLeveling.Audio
{
    /// <summary>
    /// Keeps the DLC music SEQUENCES from taking the soundtrack away from the Isekai OST.
    ///
    /// THE PROBLEM. Anomaly and Odyssey do not merely add songs to the pool the way Core
    /// does; they add MusicTransitionDefs, and a satisfied transition hands the whole
    /// soundtrack to its own sequence through MusicManagerPlay.CheckTransitions:
    ///
    ///     if (musicTransition != null &amp;&amp; musicTransition != triggeredTransition)
    ///     { triggeredTransition = musicTransition; StartSequence(...); }
    ///
    /// Once a sequence is running, MusicManagerPlay.state is Sequence and song selection
    /// stops going through ChooseNextSong at all, so the OST's own picker is never asked.
    /// Their conditions are broad and sticky rather than momentary: HorrorRelax holds for
    /// as long as a gray pall or an activated monolith is anywhere in the game, and
    /// OrbitalRelax for as long as any map sits on a space tile. On a save with those
    /// conditions standing, the custom soundtrack is simply gone.
    ///
    /// THE HOOK. Every transition is asked <c>IsTransitionSatisfied()</c>, and the answer
    /// is used twice in CheckTransitions: to START a sequence, and — in the else branch —
    /// to STOP one that no longer qualifies. Forcing the answer to false therefore both
    /// prevents the takeover and unwinds a sequence that is already running, which is why
    /// this is a better hook than blocking StartSequence would be.
    ///
    /// WHY EVERY SUBCLASS. IsTransitionSatisfied is virtual and every DLC transition
    /// overrides it (HorrorRelaxTransition, OrbitalTransition, MetalHellTransition and so
    /// on). A Harmony postfix on the base method does NOT fire for an override, so the
    /// base patch alone would change nothing. Each override is patched individually, the
    /// same approach WorldBossSizePatch takes with PawnRenderNode.GraphicFor.
    ///
    /// SCOPE. Suppression is deliberately narrow. It applies only while the OST is on AND
    /// set to replace vanilla AND the player has left the per-DLC toggle on AND the OST
    /// actually has a loaded track to play instead. Miss any of those and the DLC keeps
    /// its music, because the alternative to their sequence would be silence.
    /// </summary>
    public static class IsekaiOSTDlcMusic
    {
        private static MethodInfo baseMethod;

        /// <summary>
        /// Patch the base and every override. Called from IsekaiMod's constructor the same
        /// way the world-boss patches are, because the subclass sweep needs a live Harmony
        /// instance rather than an attribute.
        /// </summary>
        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                Type baseType = typeof(MusicTransition);
                baseMethod = AccessTools.Method(baseType, nameof(MusicTransition.IsTransitionSatisfied));
                if (baseMethod == null)
                {
                    Log.Warning("[Isekai OST] MusicTransition.IsTransitionSatisfied not found; "
                              + "DLC music override disabled.");
                    return;
                }

                var postfix = new HarmonyMethod(typeof(IsekaiOSTDlcMusic), nameof(Postfix));
                harmony.Patch(baseMethod, postfix: postfix);

                int overrides = 0;
                foreach (Type sub in baseType.Assembly.GetTypes())
                {
                    if (!sub.IsSubclassOf(baseType) || sub.IsAbstract) continue;
                    try
                    {
                        MethodInfo declared = sub.GetMethod(
                            nameof(MusicTransition.IsTransitionSatisfied),
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                            | BindingFlags.DeclaredOnly,
                            null, Type.EmptyTypes, null);
                        if (declared == null) continue;

                        harmony.Patch(declared, postfix: postfix);
                        overrides++;
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"[Isekai OST] Could not patch {sub.Name}.IsTransitionSatisfied: {ex.Message}");
                    }
                }

                Log.Message($"[Isekai OST] DLC music override ready: {overrides + 1} transition "
                          + $"checks patched (base + {overrides} overrides).");
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai OST] DLC music override failed to install: {ex.Message}");
            }
        }

        [HarmonyPostfix]
        public static void Postfix(MusicTransition __instance, ref bool __result)
        {
            // Only ever turns a yes into a no. A transition the game has already declined
            // is none of our business.
            if (!__result) return;

            try
            {
                if (ShouldSuppress(__instance)) __result = false;
            }
            catch
            {
                // Runs inside the per-frame music update; a thrown exception here would
                // repeat every frame. Leaving __result alone just gives the DLC its music.
            }
        }

        /// <summary>
        /// True when this transition belongs to a DLC the player has chosen to override,
        /// and the OST is in a position to actually play something instead.
        /// </summary>
        private static bool ShouldSuppress(MusicTransition transition)
        {
            if (!IsekaiLevelingSettings.EnableIsekaiOST) return false;
            if (!IsekaiLevelingSettings.IsekaiOSTReplacesVanilla) return false;

            string packageId = transition?.def?.modContentPack?.PackageId;
            if (string.IsNullOrEmpty(packageId)) return false;

            bool wanted;
            if (packageId == ModContentPack.AnomalyModPackageId)
                wanted = IsekaiLevelingSettings.OSTOverrideAnomalyMusic;
            else if (packageId == ModContentPack.OdysseyModPackageId)
                wanted = IsekaiLevelingSettings.OSTOverrideOdysseyMusic;
            else
                return false;                       // Core, Royalty, Ideology, other mods

            if (!wanted) return false;

            // Never trade a DLC sequence for silence. Clips resolve asynchronously, so an
            // OST track can exist as a def while its audio is still null.
            return HasPlayableTrack();
        }

        private static bool HasPlayableTrack()
        {
            List<SongDef> pool = IsekaiOST.Pool;
            if (pool == null) return false;
            for (int i = 0; i < pool.Count; i++)
                if (pool[i]?.clip != null) return true;
            return false;
        }
    }
}
