using HarmonyLib;
using System;
using Verse;

namespace AutoCastSpecialistCommands
{
    [StaticConstructorOnStartup]
    public static class ResearchReinvented
    {
        public static bool isModActive = false;
        public static bool success = true;

        static ResearchReinvented()
        {
            isModActive = ModLister.GetActiveModWithIdentifier("PeteTimesSix.ResearchReinvented") != null;
        }

        public static void TryToPatch(Harmony harmony)
        {
            if (!isModActive) return;
            try
            {
                HarmonyMethod researchPostfix = new HarmonyMethod(typeof(Patch_JobDriver_Research_MakeNewToils).GetMethod("Postfix"));
                harmony.Patch(AccessTools.Method(AccessTools.TypeByName("PeteTimesSix.ResearchReinvented.Rimworld.JobDrivers.JobDriver_Analyse"), "MakeNewToils"), postfix: researchPostfix);
                harmony.Patch(AccessTools.Method(AccessTools.TypeByName("PeteTimesSix.ResearchReinvented.Rimworld.JobDrivers.JobDriver_AnalyseInPlace"), "MakeNewToils"), postfix: researchPostfix);
                harmony.Patch(AccessTools.Method(AccessTools.TypeByName("PeteTimesSix.ResearchReinvented.Rimworld.JobDrivers.JobDriver_AnalyseTerrain"), "MakeNewToils"), postfix: researchPostfix);
                harmony.Patch(AccessTools.Method(AccessTools.TypeByName("PeteTimesSix.ResearchReinvented.Rimworld.JobDrivers.JobDriver_InterrogatePrisoner"), "MakeNewToils"), postfix: researchPostfix);
                harmony.Patch(AccessTools.Method(AccessTools.TypeByName("PeteTimesSix.ResearchReinvented.Rimworld.JobDrivers.JobDriver_LearnRemotely"), "MakeNewToils"), postfix: researchPostfix);
                harmony.Patch(AccessTools.Method(AccessTools.TypeByName("PeteTimesSix.ResearchReinvented.Rimworld.JobDrivers.JobDriver_ResearchRR"), "MakeNewToils"), postfix: researchPostfix);

#if DEBUG
                Log.Message("[AutoCastSpecialistCommands] Applied compatibility patches for ResearchReinvented.");
#endif
            }
            catch (Exception e)
            {
                Log.Warning("[AutoCastSpecialistCommands] Failed to apply ResearchReinvented compatibility patches: " + e.Message);
                success = false;
            }
        }
    }
}
