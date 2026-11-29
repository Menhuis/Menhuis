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

        [HarmonyPatch(typeof(PawnRenderNode_AnimalPart), "GraphicFor")]
        public static class PawnGraphicSet_GraphicFor_Patch
        {
            public static void Postfix(PawnRenderNode_AnimalPart __instance, Pawn pawn, ref Graphic __result)
            {
                if (pawn.RaceProps.Humanlike is false && pawn.Drawer.renderer.CurRotDrawMode == RotDrawMode.Rotting)
                {
                    if (pawn.ageTracker.CurKindLifeStage is PawnKindLifeStageAdditional pawnKindLifeStageAdditional)
                    {
                        if (pawnKindLifeStageAdditional.rottingBodyGraphicData != null)
                        {
                            if (pawn.gender != Gender.Female || pawnKindLifeStageAdditional.femaleRottingBodyGraphicData == null)
                            {
                                __result = pawnKindLifeStageAdditional.rottingBodyGraphicData.GraphicColoredFor(pawn);
                            }
                            else
                            {
                                __result = pawnKindLifeStageAdditional.femaleRottingBodyGraphicData.GraphicColoredFor(pawn);
                            }
                        }
                    }
                }
            }
        }
    }
}