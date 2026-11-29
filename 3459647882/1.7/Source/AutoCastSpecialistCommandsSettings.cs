using Verse;

namespace AutoCastSpecialistCommands
{
    public class AutoCastSpecialistCommandsSettings : ModSettings
    {
        public bool enableAutoCastFarmingCommand = true;
        public bool enableAutoCastMiningCommand = true;
        public bool enableAutoCastProductionCommand = true;
        public bool enableAutoCastResearchCommand = true;

        public bool enableAutoCastCookingCommand = true;
        public bool enableAutoCastVoidCommand = true;
        public bool enableAutoCastMajordomoWorkCommand = false;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enableAutoCastFarmingCommand, "enableAutoCastFarmingCommand", true);
            Scribe_Values.Look(ref enableAutoCastMiningCommand, "enableAutoCastMiningCommand", true);
            Scribe_Values.Look(ref enableAutoCastProductionCommand, "enableAutoCastProductionCommand", true);
            Scribe_Values.Look(ref enableAutoCastResearchCommand, "enableAutoCastResearchCommand", true);

            Scribe_Values.Look(ref enableAutoCastCookingCommand, "enableAutoCastCookingCommand", true);
            Scribe_Values.Look(ref enableAutoCastVoidCommand, "enableAutoCastVoidCommand", true);
            Scribe_Values.Look(ref enableAutoCastMajordomoWorkCommand, "enableAutoCastMajordomoWorkCommand", false);
            base.ExposeData();
        }
    }
}
