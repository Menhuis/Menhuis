using RimWorld;
using UnityEngine;
using Verse;

namespace KeepConverting
{
    public class KeepConverting : Mod
    {
        public static KeepConvertingSettings settings;
        public KeepConverting(ModContentPack content) : base(content)
        {
            settings = GetSettings<KeepConvertingSettings>();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listingStandard = new();
            listingStandard.Begin(inRect);

            listingStandard.Label("KC_SettingsTicksBetweenChecksLabel".Translate(KeepConvertingSettings.ticksBetweenChecks));
            KeepConvertingSettings.ticksBetweenChecks = (int)listingStandard.Slider(KeepConvertingSettings.ticksBetweenChecks, 1, 60000);
            listingStandard.Label("KC_SettingsTicksBetweenChecksDesc".Translate());
            listingStandard.Label("");

            listingStandard.CheckboxLabeled("KC_SettingsEnableMaxDistanceLabel".Translate(), ref KeepConvertingSettings.limitDistanceToTriggerAutoConvert, "KC_SettingsEnableMaxDistanceDesc".Translate());

            listingStandard.Label("KC_SettingsMaxDistanceLabel".Translate(KeepConvertingSettings.maxDistanceToTriggerAutoConvert));
            KeepConvertingSettings.maxDistanceToTriggerAutoConvert = (int)listingStandard.Slider(KeepConvertingSettings.maxDistanceToTriggerAutoConvert, 1, 1000);
            listingStandard.Label("");

            listingStandard.CheckboxLabeled("KC_SettingsAllowWakeupLabel".Translate(), ref KeepConvertingSettings.allowWakingUpTarget, "KC_SettingsAllowWakeupDesc".Translate());
            listingStandard.Label("");

            listingStandard.CheckboxLabeled("KC_SettingsSkipWhenConversionRitualOffPenaltyLabel".Translate(), ref KeepConvertingSettings.skipWhenConversionRitualOffPenalty, "KC_SettingsSkipWhenConversionRitualOffPenaltyDesc".Translate());

            listingStandard.End();
        }

        public override string SettingsCategory() => "KC_SettingsTitle".Translate();
    }
}