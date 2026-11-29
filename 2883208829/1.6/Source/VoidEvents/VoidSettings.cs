using UnityEngine;
using Verse;

namespace VoidEvents
{
    public class VoidSettings : ModSettings
    {
        public static bool EnableVoidExpansion = true;
        public static bool EnableVoidContact = true;
        public static bool EnableSpawnOfNewVoidBasesNearby = true;
        public static int MaxAmountOfNewVoidBasesNearby = 10;
        public static bool IncludeN7MonstersInManhunterEvents = true;

        /// <summary>Volume of a tamed (or otherwise friendly) Stalker's breathing, 0 = silent, 1 = default quiet level.</summary>
        public static float TamedStalkerBreathingVolume = 1f;
        /// <summary>Keep the vanilla ambience frozen while a hostile Stalker is on the map (original mod behaviour).</summary>
        public static bool SilenceAmbienceNearHostileStalker = true;
        /// <summary>Make sure freshly generated V.O.I.D. bases actually contain their garrison.</summary>
        public static bool EnsureBaseGarrison = true;

        /// <summary>Footfall dust, smoke, growls and the extra hit and strike effects of the monsters.</summary>
        public static bool MonsterEffects = true;
        /// <summary>Scales the monsters' footsteps, growls and attack sounds. 0 = silent.</summary>
        public static float MonsterSoundVolume = 1f;
        /// <summary>Scales the screen shake from giant footsteps. 0 = none. The game's own screen shake option still applies on top.</summary>
        public static float MonsterCameraShake = 0.6f;
        /// <summary>Muzzle flash, tracer and impact particles of the Gauss rifle.</summary>
        public static bool GaussEffects = true;
        /// <summary>Badly hurt V.O.I.D. shooters pull back out of sight, bandage themselves and rejoin the fight.</summary>
        public static bool SmarterVoidTactics = true;
        /// <summary>Scales how many defenders a freshly generated V.O.I.D. base gets (1 = normal).</summary>
        public static float GarrisonSize = 1f;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref EnableVoidExpansion, "EnableVoidExpansion", true);
            Scribe_Values.Look(ref EnableVoidContact, "EnableVoidContact", true);
            Scribe_Values.Look(ref EnableSpawnOfNewVoidBasesNearby, "EnableSpawnOfNewVoidBasesNearby", true);
            Scribe_Values.Look(ref IncludeN7MonstersInManhunterEvents, "IncludeN7MonstersInManhunterEvents", true);
            Scribe_Values.Look(ref MaxAmountOfNewVoidBasesNearby, "MaxAmountOfNewVoidBasesNearby", 10);
            Scribe_Values.Look(ref TamedStalkerBreathingVolume, "TamedStalkerBreathingVolume", 1f);
            Scribe_Values.Look(ref SilenceAmbienceNearHostileStalker, "SilenceAmbienceNearHostileStalker", true);
            Scribe_Values.Look(ref EnsureBaseGarrison, "EnsureBaseGarrison", true);
            Scribe_Values.Look(ref MonsterEffects, "MonsterEffects", true);
            Scribe_Values.Look(ref MonsterSoundVolume, "MonsterSoundVolume", 1f);
            Scribe_Values.Look(ref MonsterCameraShake, "MonsterCameraShake", 0.6f);
            Scribe_Values.Look(ref GaussEffects, "GaussEffects", true);
            Scribe_Values.Look(ref SmarterVoidTactics, "SmarterVoidTactics", true);
            Scribe_Values.Look(ref GarrisonSize, "GarrisonSize", 1f);
        }

        public void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);
            listing.CheckboxLabeled("Void.EnableVoidExpansion".Translate(), ref EnableVoidExpansion);
            listing.CheckboxLabeled("Void.EnableSpawnOfNewVoidBasesNearby".Translate(), ref EnableSpawnOfNewVoidBasesNearby);
            if (EnableSpawnOfNewVoidBasesNearby)
            {
                listing.SliderLabeled("Void.MaxAmountOfNewVoidBasesNearby".Translate(), ref MaxAmountOfNewVoidBasesNearby,
                    MaxAmountOfNewVoidBasesNearby.ToString(), 0, 100);
            }
            listing.CheckboxLabeled("Void.EnableVoidContact".Translate(), ref EnableVoidContact);
            listing.CheckboxLabeled("Void.IncludeN7MonstersInManhunterEvents".Translate(), ref IncludeN7MonstersInManhunterEvents);
            listing.GapLine();
            listing.CheckboxLabeled("Void.EnsureBaseGarrison".Translate(), ref EnsureBaseGarrison, "Void.EnsureBaseGarrisonTip".Translate());
            listing.SliderLabeled("Void.GarrisonSize".Translate(), ref GarrisonSize,
                GarrisonSize.ToStringPercent(), 0.5f, 2f, "Void.GarrisonSizeTip".Translate());
            listing.CheckboxLabeled("Void.SmarterVoidTactics".Translate(), ref SmarterVoidTactics, "Void.SmarterVoidTacticsTip".Translate());
            listing.GapLine();
            listing.CheckboxLabeled("Void.GaussEffects".Translate(), ref GaussEffects, "Void.GaussEffectsTip".Translate());
            listing.CheckboxLabeled("Void.MonsterEffects".Translate(), ref MonsterEffects, "Void.MonsterEffectsTip".Translate());
            if (MonsterEffects)
            {
                listing.SliderLabeled("Void.MonsterSoundVolume".Translate(), ref MonsterSoundVolume,
                    MonsterSoundVolume.ToStringPercent(), 0f, 1.5f, "Void.MonsterSoundVolumeTip".Translate());
                listing.SliderLabeled("Void.MonsterCameraShake".Translate(), ref MonsterCameraShake,
                    MonsterCameraShake.ToStringPercent(), 0f, 1f, "Void.MonsterCameraShakeTip".Translate());
            }
            listing.GapLine();
            listing.SliderLabeled("Void.TamedStalkerBreathingVolume".Translate(), ref TamedStalkerBreathingVolume,
                TamedStalkerBreathingVolume.ToStringPercent(), 0f, 1f, "Void.TamedStalkerBreathingVolumeTip".Translate());
            listing.CheckboxLabeled("Void.SilenceAmbienceNearHostileStalker".Translate(), ref SilenceAmbienceNearHostileStalker,
                "Void.SilenceAmbienceNearHostileStalkerTip".Translate());
            listing.End();
        }
    }
}
