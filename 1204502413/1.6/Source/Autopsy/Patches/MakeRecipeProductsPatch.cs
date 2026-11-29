using System.Collections.Generic;
using System.Linq;
using Autopsy.Util;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Autopsy
{
    [HarmonyPatch(typeof(GenRecipe), nameof(GenRecipe.MakeRecipeProducts))]
    [HarmonyPatch(MethodType.Normal)]
    public static class MakeRecipeProductsPatch
    {
        [HarmonyPostfix]
        //MakeRecipeProducts(RecipeDef recipeDef, Pawn worker, List<Thing> ingredients, Thing dominantIngredient, IBillGiver billGiver, Precept_ThingStyle precept = null, ThingStyleDef style = null, int? overrideGraphicIndex = null)
        public static void Postfix(ref IEnumerable<Thing> __result, RecipeDef recipeDef, Pawn worker, List<Thing> ingredients, Thing dominantIngredient, IBillGiver billGiver, Precept_ThingStyle precept = null, ThingStyleDef style = null, int? overrideGraphicIndex = null)
        {
            if (Constants.HumanRecipeDefs.Contains(recipeDef))
            {
                RecipeInfo recipeSettings = null;
                float skillChance = worker.GetStatValue(StatDefOf.MedicalSurgerySuccessChance);
                if (recipeDef.Equals(AutopsyRecipeDefs.AutopsyBasic))
                {
                    recipeSettings = new RecipeInfo(
                        AutopsySettings.BasicAutopsyOrganMaxChance,
                        AutopsySettings.BasicAutopsyCorpseAge * 2500,
                        AutopsySettings.BasicAutopsyBionicMaxChance,
                        AutopsySettings.BasicAutopsyMaxNumberOfOrgans,
                        AutopsySettings.BasicAutopsyFrozenDecay);
                    skillChance *= AutopsySettings.BasicAutopsyMedicalSkillScaling;
                }
                else if (recipeDef.Equals(AutopsyRecipeDefs.AutopsyAdvanced))
                {
                    recipeSettings = new RecipeInfo(
                        AutopsySettings.AdvancedAutopsyOrganMaxChance,
                        AutopsySettings.AdvancedAutopsyCorpseAge * 2500,
                        AutopsySettings.AdvancedAutopsyBionicMaxChance,
                        AutopsySettings.AdvancedAutopsyMaxNumberOfOrgans,
                        AutopsySettings.AdvancedAutopsyFrozenDecay);
                    skillChance *= AutopsySettings.AdvancedAutopsyMedicalSkillScaling;
                }
                else if (recipeDef.Equals(AutopsyRecipeDefs.AutopsyGlitterworld))
                {
                    recipeSettings = new RecipeInfo(
                        AutopsySettings.GlitterAutopsyOrganMaxChance,
                        AutopsySettings.GlitterAutopsyCorpseAge * 2500,
                        AutopsySettings.GlitterAutopsyBionicMaxChance,
                        AutopsySettings.GlitterAutopsyMaxNumberOfOrgans,
                        AutopsySettings.GlitterAutopsyFrozenDecay);
                    skillChance *= AutopsySettings.GlitterAutopsyMedicalSkillScaling;
                }
                else if (recipeDef.Equals(AutopsyRecipeDefs.AutopsyAnimal))
                {
                    recipeSettings = new RecipeInfo(
                        0f,
                        0,
                        AutopsySettings.AnimalAutopsyBionicMaxChance,
                        AutopsySettings.AnimalAutopsyMaxNumberOfOrgans,
                        0);
                    skillChance *= AutopsySettings.AnimalAutopsyMedicalSkillScaling;
                }

                if (recipeSettings == null) return;
                List<Thing> result = __result as List<Thing> ?? __result.ToList();
                foreach (Corpse corpse in ingredients.OfType<Corpse>())
                    result.AddRange(
                        NewMedicalRecipesUtility.TraverseBody(recipeSettings, corpse, skillChance));

                if (recipeDef.Equals(AutopsyRecipeDefs.AutopsyBasic))
                {
                    worker.needs?.mood?.thoughts?.memories?.TryGainMemory(AutopsyRecipeDefs.HarvestedHumanlikeCorpse, null);
                    foreach (Pawn pawn in worker.Map.mapPawns.SpawnedPawnsInFaction(worker.Faction))
                        if (pawn != worker)
                            pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(
                                AutopsyRecipeDefs.KnowHarvestedHumanlikeCorpse, null);
                }

                __result = result;
            }
        }
    }
}