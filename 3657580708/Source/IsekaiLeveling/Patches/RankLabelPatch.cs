using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// Patches TraitDegreeData.GetLabelCapFor to preserve uppercase rank letters.
    /// RimWorld's GenText.CapitalizeFirst lowercases everything then capitalizes 
    /// only the first character, turning "Rank F" into "Rank f".
    /// This postfix re-uppercases the rank letter for our rank traits.
    /// </summary>
    [HarmonyPatch]
    public static class TraitDegreeData_GetLabelCapFor_Patch
    {
        private static readonly string RankPrefix = "Rank ";

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(TraitDegreeData), nameof(TraitDegreeData.GetLabelCapFor), new[] { typeof(Pawn) });
        }

        [HarmonyPostfix]
        public static void Postfix(ref string __result)
        {
            if (__result == null || !__result.StartsWith(RankPrefix))
                return;

            string rankPart = __result.Substring(RankPrefix.Length);

            // Only LETTER ranks are initials that must be shouted ("Rank f" -> "Rank F",
            // "Rank ss" -> "Rank SS"). Nation is an actual word, so uppercasing it gave
            // "Rank NATION"; leave word ranks in proper case.
            bool letterRank = rankPart.Length > 0 && rankPart.Length <= 3;
            if (letterRank)
            {
                foreach (char c in rankPart)
                {
                    if ("FEDCBASfedcbas".IndexOf(c) < 0) { letterRank = false; break; }
                }
            }

            if (!letterRank)
            {
                // Word rank: capitalise the first letter only.
                __result = RankPrefix + char.ToUpperInvariant(rankPart[0]) + rankPart.Substring(1).ToLowerInvariant();
                return;
            }

            string upper = rankPart.ToUpperInvariant();
            if (rankPart != upper)
            {
                __result = RankPrefix + upper;
            }
        }
    }
}
