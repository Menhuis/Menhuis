using HarmonyLib;
using UnityEngine;
using Verse;

namespace AutoCastSpecialistCommands
{
    public class AutoCastSpecialistCommands : Mod
    {
        public static AutoCastSpecialistCommandsSettings settings;
        public static Harmony harmony;

        public AutoCastSpecialistCommands(ModContentPack content) : base(content)
        {
            settings = GetSettings<AutoCastSpecialistCommandsSettings>();
            harmony = new Harmony("net.linnun.autocastspecialistcommands");
            harmony.PatchAll();

            // Optional patches
            ResearchReinvented.TryToPatch(harmony);
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new();
            listing.Begin(inRect);
            listing.Label("Tip: You can also right click on these abilities in-game to toggle auto-cast");
            listing.CheckboxLabeled("Auto-Cast Farming Command", ref settings.enableAutoCastFarmingCommand, "Auto-casts Farming Command when starting to sow or harvest plants.");
            listing.CheckboxLabeled("Auto-Cast Mining Command", ref settings.enableAutoCastMiningCommand, "Auto-casts Mining Command when starting to mine.");
            listing.CheckboxLabeled("Auto-Cast Production Command", ref settings.enableAutoCastProductionCommand, "Auto-casts Production Command when starting bill tasks.");
            listing.CheckboxLabeled("Auto-Cast Research Command", ref settings.enableAutoCastResearchCommand, "Auto-casts Research Command when starting researching.");

            bool cookingCommandExists = AutoCastDefs.CookingCommandDef != null;
            if (cookingCommandExists)
            {
                listing.CheckboxLabeled("Auto-Cast Prepare Feast", ref settings.enableAutoCastCookingCommand, "Auto-casts Prepare Feast when starting to cook or butcher.");
            }

            bool anomalyExists = AccessTools.TypeByName("RimWorld.JobDriver_StudyInteract") != null;
            bool voidCommandExists = AutoCastDefs.VoidCommandDef != null;
            if (anomalyExists && voidCommandExists)
            {
                listing.CheckboxLabeled("Auto-Cast Void Suggestion", ref settings.enableAutoCastVoidCommand, "Auto-casts Void Suggestion when starting to dark study captured entities.");
            }

            bool majordomoWorkCommandExists = AutoCastDefs.MajordomoWorkCommandDef != null;
            if (majordomoWorkCommandExists)
            {
                listing.CheckboxLabeled("Auto-Cast Majordomo's Work Command", ref settings.enableAutoCastMajordomoWorkCommand, "Auto-casts Majordomo's Work Command when starting bill tasks.");
            }
            listing.End();
        }

        public override string SettingsCategory() => "Auto-Cast Specialist Commands";
    }
}