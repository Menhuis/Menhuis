using HarmonyLib;
using Verse;

namespace VoidEvents
{
    public class PawnKindLifeStageAdditional : PawnKindLifeStage
    {
        public GraphicData rottingBodyGraphicData;

        public GraphicData femaleRottingBodyGraphicData;

        [HarmonyPatch(typeof(PawnKindLifeStage), "ResolveReferences")]
        public static class PawnKindLifeStage_ResolveReferences_Patch
        {
            public static void Postfix(PawnKindLifeStage __instance)
            {
                if (__instance is PawnKindLifeStageAdditional pawnKindLifeStageAdditional)
                {
                    pawnKindLifeStageAdditional.ResolveReferencesAdditional();
                }
            }
        }

        public void ResolveReferencesAdditional()
        {
            if (rottingBodyGraphicData != null && rottingBodyGraphicData.graphicClass == null)
            {
                rottingBodyGraphicData.graphicClass = typeof(Graphic_Multi);
            }
            if (femaleRottingBodyGraphicData != null && femaleRottingBodyGraphicData.graphicClass == null)
            {
                femaleRottingBodyGraphicData.graphicClass = typeof(Graphic_Multi);
            }
        }

        [HarmonyPatch(typeof(PawnGraphicSet), "ResolveAllGraphics")]
        public static class PawnGraphicSet_ResolveAllGraphics_Patch
        {
            public static void Postfix(PawnGraphicSet __instance)
            {
                if (__instance.pawn.RaceProps.Humanlike is false)
                {
                    if (__instance.pawn.ageTracker.CurKindLifeStage is PawnKindLifeStageAdditional pawnKindLifeStageAdditional)
                    {
                        if (pawnKindLifeStageAdditional.rottingBodyGraphicData != null)
                        {
                            if (__instance.pawn.gender != Gender.Female || pawnKindLifeStageAdditional.femaleRottingBodyGraphicData == null)
                            {
                                __instance.rottingGraphic = pawnKindLifeStageAdditional.rottingBodyGraphicData.GraphicColoredFor(__instance.pawn);
                            }
                            else
                            {
                                __instance.rottingGraphic = pawnKindLifeStageAdditional.femaleRottingBodyGraphicData.GraphicColoredFor(__instance.pawn);
                            }
                        }
                    }
                }
            }
        }
    }
}