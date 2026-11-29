using System;
using EncounterFramework;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace VoidEvents
{
    public class WorldObjectCompProperties_VoidReinforcements : WorldObjectCompProperties_TimedDetectionRaids
    {
        public IntRange reinforcementTicksInterval;
        public ThreatGenerator threatGenerator;
        public WorldObjectCompProperties_VoidReinforcements()
        {
            this.compClass = typeof(VoidReinforcements);
        }
    }
    public class VoidReinforcements : TimedDetectionRaids
    {
        public bool planetKillerIsDestroyed;
        public WorldObjectCompProperties_VoidReinforcements Props => base.props as WorldObjectCompProperties_VoidReinforcements;
        [HarmonyPatch(typeof(TimedDetectionRaids), "StartDetectionCountdown")]
        public static class TimedDetectionRaids_StartDetectionCountdown_Patch
        {
            public static void Prefix(TimedDetectionRaids __instance, ref int ticks, ref int notifyTicks)
            {
                if (__instance is VoidReinforcements comp)
                {
                    ticks = comp.Props.reinforcementTicksInterval.RandomInRange;
                }
            }
        }

        private const int CheckInterval = 60;

        // These members of TimedDetectionRaids are private (not protected), so even this subclass cannot use them
        // directly at runtime (FieldAccessException); reach them through Harmony instead.
        private static readonly AccessTools.FieldRef<TimedDetectionRaids, int> TicksLeftToSendRaidRef =
            AccessTools.FieldRefAccess<TimedDetectionRaids, int>("ticksLeftToSendRaid");
        private static readonly AccessTools.FieldRef<TimedDetectionRaids, int> RaidsSentCountRef =
            AccessTools.FieldRefAccess<TimedDetectionRaids, int>("raidsSentCount");
        private static readonly Func<TimedDetectionRaids, Faction> RaidFactionGetter =
            AccessTools.MethodDelegate<Func<TimedDetectionRaids, Faction>>(
                AccessTools.PropertyGetter(typeof(TimedDetectionRaids), "RaidFaction"));

        public override void CompTick()
        {
            MapParent mapParent = (MapParent)parent;
            if (planetKillerIsDestroyed || !mapParent.HasMap)
            {
                ResetCountdown();
                return;
            }
            // The threat scan is comparatively expensive, so the countdown advances in one second steps.
            ref int ticksLeftToSendRaid = ref TicksLeftToSendRaidRef(this);
            if (ticksLeftToSendRaid <= 0 || !parent.IsHashIntervalTick(CheckInterval) || !GenHostility.AnyHostileActiveThreatTo(mapParent.Map, RaidFactionGetter(this)))
            {
                return;
            }
            ticksLeftToSendRaid -= CheckInterval;
            if (ticksLeftToSendRaid <= 0)
            {
                Props.threatGenerator.GenerateThreat(mapParent.Map);
                ticksLeftToSendRaid = Props.reinforcementTicksInterval.RandomInRange;
                RaidsSentCountRef(this)++;
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref planetKillerIsDestroyed, "planetKillerIsDestroyed");
        }
    }
}
