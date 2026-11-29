using RimWorld;
using Verse;

namespace AutoCastSpecialistCommands
{
    public static class AutoCastDefs
    {
        public static readonly AbilityDef FarmingCommandDef = DefDatabase<AbilityDef>.GetNamed("FarmingCommand", false);
        public static readonly AbilityDef MiningCommandDef = DefDatabase<AbilityDef>.GetNamed("MiningCommand", false);
        public static readonly AbilityDef ProductionCommandDef = DefDatabase<AbilityDef>.GetNamed("ProductionCommand", false);
        public static readonly AbilityDef ResearchCommandDef = DefDatabase<AbilityDef>.GetNamed("ResearchCommand", false);

        public static AbilityDef CookingCommandDef => DefDatabase<AbilityDef>.GetNamed("SO_ButcherCommand", false);
        public static AbilityDef VoidCommandDef => DefDatabase<AbilityDef>.GetNamed("SO_VoidCommand", false);
        public static AbilityDef MajordomoWorkCommandDef => DefDatabase<AbilityDef>.GetNamed("VME_WorkCommand", false);
    }
}
