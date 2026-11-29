using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.Audio
{
    /// <summary>
    /// Plays the Isekai original soundtrack in place of RimWorld's own music.
    ///
    /// WHERE THIS HOOKS. MusicManagerPlay.ChooseNextSong is the single funnel for every
    /// ordinary song pick, so a postfix there is enough to take over the playlist without
    /// touching pacing, danger detection, volume prefs or anything else the manager does.
    /// Two paths deliberately do NOT route through it and are therefore left alone:
    ///   - music SEQUENCES (MusicSequenceWorker.SelectSong) drive ritual and anima music,
    ///     which is scripted to a specific moment and should stay vanilla
    ///   - ForcePlaySong, used by the credits and dev tools
    ///
    /// NO IMMEDIATE REPEATS. Vanilla keeps its own recentSongs queue of 7, but that queue is
    /// sized for RimWorld's ~30 track library; against a 6 track pool it would empty the
    /// candidate list and hit the "clear history and retry" fallback, which can hand back
    /// the song that just finished. This keeps its own short history instead, sized to the
    /// pool, so a track can never follow itself and the rotation still feels random.
    /// </summary>
    public static class IsekaiOST
    {
        /// <summary>Every SongDef whose defName starts with this belongs to the Isekai OST.</summary>
        public const string DefNamePrefix = "Isekai_OST_";

        /// <summary>Seconds of fade at each end of a track. Clamped for short clips.</summary>
        private const float FadeSeconds = 3f;

        /// <summary>How many recent tracks to avoid, before the pool size limits it further.</summary>
        private const int MaxHistory = 3;

        private static List<SongDef> pool;
        private static readonly Queue<SongDef> recent = new Queue<SongDef>();

        /// <summary>
        /// The OST tracks, resolved once from the def database. An empty result is never
        /// cached: the first pick can land before defs finish loading, and caching an empty
        /// list there would silence the OST for the whole session.
        /// </summary>
        public static List<SongDef> Pool
        {
            get
            {
                if (pool == null || pool.Count == 0)
                {
                    pool = DefDatabase<SongDef>.AllDefsListForReading
                        .Where(IsOurs)
                        .ToList();
                }
                return pool;
            }
        }

        public static bool IsOurs(SongDef song)
        {
            return song?.defName != null
                && song.defName.StartsWith(DefNamePrefix, StringComparison.Ordinal);
        }

        /// <summary>
        /// Aligns every OST track's tense flag with the current danger state.
        ///
        /// WHY. MusicManagerPlay fades the current song out whenever its tense flag
        /// disagrees with DangerMusicMode. These are general purpose tracks with no
        /// combat/calm split, so leaving them all non-tense would mean: raid starts, the
        /// playing track fades out, the replacement is another non-tense OST track, which
        /// fades out too - a permanent fade loop and near-silence for the whole fight.
        /// Rewriting the flag to match the moment keeps one pool serving both moods. These
        /// defs are ours and the field is runtime-only (never saved), so this is contained.
        ///
        /// Called at song-selection time AND every frame from
        /// Patch_MusicManagerPlay_HoldSong. Selection alone is not enough: the danger
        /// rating can flip at any point during a track, and vanilla re-tests the flag
        /// every frame, so a selection-time sync goes stale and the song gets cut.
        /// </summary>
        public static void SyncTense(bool tense)
        {
            List<SongDef> all = Pool;
            for (int i = 0; i < all.Count; i++)
                all[i].tense = tense;
        }

        /// <summary>
        /// Picks the next OST track, or null if none can be played right now.
        /// </summary>
        public static SongDef PickNext()
        {
            List<SongDef> all = Pool;
            if (all.Count == 0) return null;

            // Clips resolve asynchronously (SongDef.ResolveReferences defers to
            // LongEventHandler) and a missing or unreadable file leaves clip null forever.
            // PlaySong dereferences song.clip.length immediately, so handing back an
            // unloaded track would throw inside the music manager every 90 seconds.
            List<SongDef> playable = all.Where(s => s.clip != null).ToList();
            if (playable.Count == 0) return null;

            List<SongDef> candidates = playable.Where(s => !recent.Contains(s)).ToList();
            if (candidates.Count == 0)
            {
                // Safety net: history somehow covers the pool. Keep only the hard rule.
                SongDef last = recent.Count > 0 ? recent.Last() : null;
                candidates = playable.Where(s => s != last).ToList();
                if (candidates.Count == 0) candidates = playable; // single track pool
                recent.Clear();
            }

            SongDef chosen = candidates.RandomElementByWeight(s => Mathf.Max(0.0001f, s.commonality));
            if (chosen == null) return null;

            recent.Enqueue(chosen);
            // Remember at most pool-1 tracks, so a small pool still has something to pick.
            int keep = Mathf.Min(MaxHistory, playable.Count - 1);
            while (recent.Count > keep) recent.Dequeue();

            return chosen;
        }

        /// <summary>
        /// Fade envelope for a track: ramps up over the first FadeSeconds and back down over
        /// the last, so tracks ease in and out instead of cutting. Short clips get a
        /// proportionally shorter fade so the envelope still reaches full volume.
        /// </summary>
        public static float EnvelopeAt(float time, float duration)
        {
            if (duration <= 0f) return 1f;
            float fade = Mathf.Min(FadeSeconds, duration * 0.25f);
            if (fade <= 0.01f) return 1f;

            float rise = Mathf.Clamp01(time / fade);
            float fall = Mathf.Clamp01((duration - time) / fade);
            return Mathf.Clamp01(Mathf.Min(rise, fall));
        }

        /// <summary>Seconds to fade a track out when the OST is switched off mid-song.
        /// Short, because the point is to stop being heard, but not a hard cut.</summary>
        private const float DisableFadeSeconds = 2.5f;

        /// <summary>
        /// Resolved through a guarded helper rather than assigned inline, because
        /// FieldRefAccess THROWS on a missing field and this is a static initializer.
        /// An exception here would poison IsekaiOST for the whole session: every later
        /// touch of the type throws TypeInitializationException, so the soundtrack would
        /// die outright over a field rename in a game update. Null means "cannot check the
        /// state", and FadeOutNow simply stands down.
        /// </summary>
        private static readonly AccessTools.FieldRef<MusicManagerPlay, MusicManagerPlay.MusicManagerState>
            StateRef = ResolveStateRef();

        private static AccessTools.FieldRef<MusicManagerPlay, MusicManagerPlay.MusicManagerState> ResolveStateRef()
        {
            try
            {
                return AccessTools.FieldRefAccess<MusicManagerPlay, MusicManagerPlay.MusicManagerState>("state");
            }
            catch
            {
                return null;
            }
        }

        private static readonly MethodInfo StartFadeoutMethod =
            AccessTools.Method(typeof(MusicManagerPlay), "StartFadeout", new[] { typeof(float) });

        /// <summary>
        /// Fade the current track out, the same way vanilla does when a song's tense flag
        /// stops matching the moment.
        ///
        /// Only fires from the Normal state. Vanilla starts its own fadeouts (a music
        /// sequence taking over for a ritual, ForceFadeoutAndSilenceFor) and re-entering
        /// StartFadeout each frame would overwrite whatever duration those chose. Once the
        /// state is Fadeout the job is already being done, so there is nothing left to ask
        /// for.
        /// </summary>
        public static void FadeOutNow(MusicManagerPlay manager)
        {
            if (manager == null || StartFadeoutMethod == null || StateRef == null) return;
            if (StateRef(manager) != MusicManagerPlay.MusicManagerState.Normal) return;
            StartFadeoutMethod.Invoke(manager, new object[] { DisableFadeSeconds });
        }

        /// <summary>Clears the no-repeat history and the cached pool.</summary>
        public static void ResetHistory()
        {
            recent.Clear();
            pool = null;
        }
    }

    /// <summary>
    /// Takes the OST out of VANILLA'S OWN song lottery while the setting is off.
    ///
    /// THE BUG THIS FIXES. Disabling the OST used to mean only that we stopped forcing a
    /// track. The six SongDefs stayed in the def database, and vanilla builds its playlist
    /// from every SongDef there:
    ///
    ///     List&lt;SongDef&gt; list = DefDatabase&lt;SongDef&gt;.AllDefs.Where(AppropriateNow).ToList();
    ///     return list.RandomElementByWeight((SongDef s) =&gt; s.commonality);
    ///
    /// so vanilla happily picked them, and the OST turned up between vanilla tracks with
    /// the option unticked. Deleting Defs/SongDefs/IsekaiOST.xml was the only cure players
    /// found, which is not a thing anyone should have to do.
    ///
    /// WHY IT LOOKED UNREPRODUCIBLE. In the off state the tracks are left non-tense, so
    /// they can only be drawn for CALM moments. A session with steady combat sits in
    /// DangerMusicMode much of the time and may never surface one, which is how six hours
    /// of testing came back clean while other players heard it the same evening.
    ///
    /// AppropriateNow is the right seam: it is the per-song gate for both the main pool
    /// build and the retry after the recent-songs queue is cleared. It never decides
    /// whether an ALREADY PLAYING song may continue, so filtering here cannot cut a track
    /// off mid-play.
    /// </summary>
    [HarmonyPatch(typeof(MusicManagerPlay), "AppropriateNow")]
    public static class Patch_MusicManagerPlay_AppropriateNow
    {
        static bool Prepare()
        {
            if (AccessTools.Method(typeof(MusicManagerPlay), "AppropriateNow") != null) return true;
            Log.Warning("[Isekai Leveling] MusicManagerPlay.AppropriateNow not found — "
                      + "the OST cannot be filtered out of vanilla's playlist.");
            return false;
        }

        [HarmonyPostfix]
        public static void Postfix(SongDef song, ref bool __result)
        {
            if (!__result) return;                                   // already excluded
            if (IsekaiLevelingSettings.EnableIsekaiOST) return;      // on: leave it alone
            if (IsekaiOST.IsOurs(song)) __result = false;
        }
    }

    /// <summary>
    /// Takes over the song pick. Runs as a postfix so vanilla still does its own bookkeeping
    /// and we only swap the answer.
    /// </summary>
    [HarmonyPatch(typeof(MusicManagerPlay), "ChooseNextSong")]
    public static class Patch_MusicManagerPlay_ChooseNextSong
    {
        [HarmonyPostfix]
        public static void Postfix(MusicManagerPlay __instance, ref SongDef __result)
        {
            try
            {
                if (!IsekaiLevelingSettings.EnableIsekaiOST)
                {
                    // OFF. Standing down is not enough, and treating "off" as a quieter
                    // "mixed" was the bug: our SongDefs stay registered, so vanilla's own
                    // ChooseNextSong keeps drawing them out of DefDatabase like any other
                    // song. Players turned the setting off and still heard the OST between
                    // vanilla tracks, and the only fix they found was deleting the def file.
                    // Patch_MusicManagerPlay_AppropriateNow takes them out of that pool.
                    //
                    // One vanilla path skips that filter: when nothing is appropriate,
                    // ChooseNextSong logs an error and falls back to
                    // DefDatabase<SongDef>.GetRandom(), which can hand back one of ours.
                    // Rare, but it is exactly the "it played once, hours in" report, so
                    // catch it here rather than leave a gap the player cannot explain.
                    if (IsekaiOST.IsOurs(__result))
                    {
                        SongDef other = DefDatabase<SongDef>.AllDefsListForReading
                            .Where(s => !IsekaiOST.IsOurs(s))
                            .RandomElementWithFallback(null);
                        if (other != null) __result = other;
                    }
                    return;
                }

                if (!IsekaiLevelingSettings.IsekaiOSTReplacesVanilla)
                {
                    // Mixed: the OST competes on vanilla's own terms, which means
                    // calm tracks only - vanilla's tense library still covers combat.
                    IsekaiOST.SyncTense(false);
                    return;
                }

                IsekaiOST.SyncTense(__instance.DangerMusicMode);

                SongDef pick = IsekaiOST.PickNext();
                if (pick != null) __result = pick;
            }
            catch (Exception ex)
            {
                Log.WarningOnce(
                    "[Isekai Leveling] OST song selection failed, falling back to vanilla: " + ex.Message,
                    0x15E0A11);
            }
        }
    }

    /// <summary>
    /// Keeps a playing OST track from being cut off when the danger rating flips.
    ///
    /// MusicManagerPlay.MusicUpdate re-tests this EVERY FRAME:
    ///
    ///     if (IsPlaying &amp;&amp; state == Normal &amp;&amp; !songWasForced
    ///         &amp;&amp; ((DangerMusicMode &amp;&amp; !currentSong.tense)
    ///          || (!DangerMusicMode &amp;&amp; currentSong.tense)))
    ///         StartFadeout(10f);
    ///
    /// so any song whose tense flag disagrees with the current moment is faded out
    /// mid-play and replaced. SyncTense only ran when a song was CHOSEN, which left a
    /// whole song's worth of time in which the world could change under it: a raid
    /// landing, the last manhunter dying, or simply the map's threat rating crossing
    /// StoryDanger.High and back. Each crossing cut the track. That is the "it changes
    /// song for no reason" report — the reason was real, just invisible.
    ///
    /// This has to be a PREFIX. A postfix runs after the test, by which point
    /// StartFadeout has already been called and the song is on its way out.
    ///
    /// Only in replace-vanilla mode. In mixed mode the OST is deliberately calm-only
    /// (the selection postfix pins tense = false) and handing a fight over to vanilla's
    /// tense library is the intended behaviour, not a bug to suppress.
    /// </summary>
    [HarmonyPatch(typeof(MusicManagerPlay), nameof(MusicManagerPlay.MusicUpdate))]
    public static class Patch_MusicManagerPlay_HoldSong
    {
        [HarmonyPrefix]
        public static void Prefix(MusicManagerPlay __instance)
        {
            try
            {
                if (__instance.disabled || !__instance.IsPlaying) return;

                // Switched off with one of ours already playing: fade it out now rather
                // than letting it run to the end. Filtering the pool only stops the NEXT
                // pick, so without this a track that started a second before the tick
                // keeps playing for minutes — which is the whole complaint for anyone
                // streaming, where "it finishes in a moment" is not good enough.
                if (!IsekaiLevelingSettings.EnableIsekaiOST)
                {
                    if (IsekaiOST.IsOurs(__instance.CurrentSong)) IsekaiOST.FadeOutNow(__instance);
                    return;
                }

                if (!IsekaiLevelingSettings.IsekaiOSTReplacesVanilla) return;

                // Only speak for our own tracks. If vanilla is playing (empty pool,
                // unresolved clips), its tense flags are its own business.
                if (!IsekaiOST.IsOurs(__instance.CurrentSong)) return;

                IsekaiOST.SyncTense(__instance.DangerMusicMode);
            }
            catch
            {
                // Never throw out of the per-frame audio update.
            }
        }
    }

    /// <summary>
    /// Applies the fade envelope and the OST volume setting.
    ///
    /// MusicUpdate reassigns audioSource.volume from scratch every frame, so scaling it in a
    /// postfix cannot compound - each frame starts from vanilla's value again. The one path
    /// that skips that assignment is the early return when the manager is disabled, which is
    /// why that is guarded below.
    /// </summary>
    [HarmonyPatch(typeof(MusicManagerPlay), nameof(MusicManagerPlay.MusicUpdate))]
    public static class Patch_MusicManagerPlay_Fade
    {
        private static readonly AccessTools.FieldRef<MusicManagerPlay, AudioSource> AudioSourceRef =
            AccessTools.FieldRefAccess<MusicManagerPlay, AudioSource>("audioSource");

        [HarmonyPostfix]
        public static void Postfix(MusicManagerPlay __instance)
        {
            try
            {
                if (__instance.disabled || !__instance.IsPlaying) return;
                if (!IsekaiOST.IsOurs(__instance.CurrentSong)) return;

                AudioSource src = AudioSourceRef(__instance);
                if (src == null) return;

                float factor = IsekaiOST.EnvelopeAt(__instance.SongTime, __instance.SongDuration)
                             * IsekaiLevelingSettings.IsekaiOSTVolume;
                if (factor >= 0.999f) return;

                src.volume = Mathf.Clamp01(src.volume * factor);
            }
            catch
            {
                // Never throw out of the per-frame audio update.
            }
        }
    }
}
