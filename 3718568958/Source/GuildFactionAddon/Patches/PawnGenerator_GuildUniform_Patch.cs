using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Postfix on PawnGenerator.GeneratePawn that catches every Guild
    /// adventurer kind (regardless of how it was spawned — roster gen,
    /// raids, visitor groups, traders, dev mode) and replaces the random
    /// vanilla apparel roll with the canonical grey uniform.
    ///
    /// Detection is by PawnKindDef defName prefix "GuildFaction_Adventurer_",
    /// so any new rank-tier kind that follows the same naming convention
    /// gets the uniform automatically.
    /// </summary>
    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn),
                  new[] { typeof(PawnGenerationRequest) })]
    public static class PawnGenerator_GuildUniform_Patch
    {
        private const string KindPrefix = "GuildFaction_Adventurer_";

        [HarmonyPostfix]
        public static void Postfix(Pawn __result)
        {
            if (__result == null || __result.Dead) return;
            var defName = __result.kindDef?.defName;
            if (string.IsNullOrEmpty(defName)) return;
            if (!defName.StartsWith(KindPrefix)) return;

            try
            {
                string suffix = defName.Substring(KindPrefix.Length);
                if (!TryParseRank(suffix, out var rank)) return;

                GuildRosterGenerator.EquipUniformGear(__result, rank);

                // Give unnamed Guild adventurers a fighting style so raid,
                // visitor, trader and duel-challenger pawns arrive with combat
                // skills that match their rank instead of PawnGenerator's roll.
                // Named roster members are re-profiled afterwards by
                // GuildRosterGenerator using their persona archetype.
                GuildSkillProfiles.ApplySkills(
                    __result, rank, GuildSkillProfiles.RandomCombatArchetype());
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Guild uniform postfix failed for {__result?.LabelShortCap}: {ex.Message}");
            }
        }

        private static bool TryParseRank(string suffix, out GuildRank rank)
        {
            switch (suffix)
            {
                case "F":      rank = GuildRank.F;   return true;
                case "E":      rank = GuildRank.E;   return true;
                case "D":      rank = GuildRank.D;   return true;
                case "C":      rank = GuildRank.C;   return true;
                case "B":      rank = GuildRank.B;   return true;
                case "A":      rank = GuildRank.A;   return true;
                case "S":      rank = GuildRank.S;   return true;
                case "SS":     rank = GuildRank.SS;  return true;
                case "SSS":    rank = GuildRank.SSS; return true;
                case "Trader": rank = GuildRank.C;   return true; // trade duty kind, C-rank uniform
                default:       rank = GuildRank.F;   return false;
            }
        }
    }
}
