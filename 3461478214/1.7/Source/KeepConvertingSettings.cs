using Verse;

namespace KeepConverting
{
    public class KeepConvertingSettings : ModSettings
    {
        public static int ticksBetweenChecks = 2500;
        public static bool limitDistanceToTriggerAutoConvert = true;
        public static int maxDistanceToTriggerAutoConvert = 1000;
        public static bool allowWakingUpTarget = true;
        public static bool skipWhenConversionRitualOffPenalty = false;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref ticksBetweenChecks, "ticksBetweenChecks", 2500);
            Scribe_Values.Look(ref limitDistanceToTriggerAutoConvert, "limitDistanceToTriggerAutoConvert", true);
            Scribe_Values.Look(ref maxDistanceToTriggerAutoConvert, "maxDistanceToTriggerAutoConvert", 50);
            Scribe_Values.Look(ref allowWakingUpTarget, "allowWakingUpTarget", true);
            Scribe_Values.Look(ref skipWhenConversionRitualOffPenalty, "skipWhenConversionRitualOffPenalty", false);
            base.ExposeData();
        }
    }
}
