using Verse;
using Verse.Sound;

namespace VoidEvents
{
    public class CompProperties_AmbientSound : CompProperties
    {
        /// <summary>Sound for a hostile / wild pawn.</summary>
        public SoundDef ambientSound;

        /// <summary>
        /// Sound for a pawn that is not hostile to the player (tamed, allied). If missing, <see cref="ambientSound"/>
        /// is used at a reduced volume.
        /// </summary>
        public SoundDef calmAmbientSound;

        public CompProperties_AmbientSound()
        {
            compClass = typeof(CompAmbientSound);
        }
    }

    /// <summary>
    /// Plays a looping sound at the pawn. The loop is chosen by whether the pawn is hostile or calm, follows the
    /// pawn when it is tamed, and only runs on the map the player is looking at.
    /// </summary>
    public class CompAmbientSound : ThingComp
    {
        private const int RefreshIntervalTicks = 60;
        // Without a dedicated calm sound the hostile loop is turned down to this fraction.
        private const float FallbackCalmVolume = 0.25f;

        private Sustainer sustainer;
        private SoundDef playing;
        private float appliedVolume = 1f;

        public CompProperties_AmbientSound Props => (CompProperties_AmbientSound)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            // Wait until loading is over so the sustainer is not created while the map is still being built.
            LongEventHandler.ExecuteWhenFinished(Refresh);
        }

        public override void CompTick()
        {
            if (parent.IsHashIntervalTick(RefreshIntervalTicks))
            {
                Refresh();
            }
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            StopSound();
        }

        private void Refresh()
        {
            if (parent.Destroyed)
            {
                StopSound();
                return;
            }

            SoundDef wanted = null;
            float volume = 1f;
            if (parent.Spawned && parent.Map == Find.CurrentMap && parent is Pawn pawn && !pawn.Dead)
            {
                if (StalkerAudio.IsCalm(pawn))
                {
                    wanted = Props.calmAmbientSound ?? Props.ambientSound;
                    volume = VoidSettings.TamedStalkerBreathingVolume;
                    if (Props.calmAmbientSound == null)
                    {
                        volume *= FallbackCalmVolume;
                    }
                    if (volume <= 0.001f)
                    {
                        wanted = null;
                    }
                }
                else
                {
                    wanted = Props.ambientSound;
                }
            }

            if (wanted != playing || (sustainer != null && sustainer.Ended))
            {
                StopSound();
                if (wanted != null)
                {
                    StartSound(wanted);
                }
            }
            if (sustainer != null && volume != appliedVolume)
            {
                sustainer.info.volumeFactor = volume;
                appliedVolume = volume;
            }
        }

        private void StartSound(SoundDef def)
        {
            sustainer = def.TrySpawnSustainer(SoundInfo.InMap(parent));
            // If the sound could not start (no audio device, too many sustainers) leave "playing" empty so the
            // next refresh tries again instead of assuming it is running.
            playing = sustainer != null ? def : null;
            appliedVolume = 1f; // a fresh sustainer starts at full volume; Refresh applies the real one right after
        }

        private void StopSound()
        {
            if (sustainer != null)
            {
                sustainer.End();
                sustainer = null;
            }
            playing = null;
        }
    }
}
