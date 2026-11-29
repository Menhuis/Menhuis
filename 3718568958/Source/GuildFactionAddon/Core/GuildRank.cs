using System.Collections.Generic;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Guild adventurer rank, aligned with IsekaiLeveling's Isekai_Rank_* traits.
    /// Also defines the canonical 40-slot hierarchy and level bands.
    /// </summary>
    public enum GuildRank
    {
        F = 0,
        E = 1,
        D = 2,
        C = 3,
        B = 4,
        A = 5,
        S = 6,
        SS = 7,
        SSS = 8,
    }

    public static class GuildRankExtensions
    {
        /// <summary>
        /// Fixed 40-slot composition. Order matters for generation:
        /// slot 0 is always the SSS (Leo); slot 1 is always the SS (Guild Master).
        /// </summary>
        public static readonly GuildRank[] RosterComposition = BuildComposition();

        private static GuildRank[] BuildComposition()
        {
            var list = new List<GuildRank>(40);
            list.Add(GuildRank.SSS);               // 1 Hero (Leo)
            list.Add(GuildRank.SS);                // 1 Guild Master
            for (int i = 0; i < 5; i++) list.Add(GuildRank.S);
            for (int i = 0; i < 6; i++) list.Add(GuildRank.A);
            for (int i = 0; i < 8; i++) list.Add(GuildRank.B);
            for (int i = 0; i < 8; i++) list.Add(GuildRank.C);
            for (int i = 0; i < 6; i++) list.Add(GuildRank.D);
            for (int i = 0; i < 3; i++) list.Add(GuildRank.E);
            for (int i = 0; i < 2; i++) list.Add(GuildRank.F);
            return list.ToArray();
        }

        /// <summary>Rank suffix used by IsekaiLeveling trait defNames (e.g. "SSS" -> Isekai_Rank_SSS).</summary>
        public static string ToRankSuffix(this GuildRank rank) => rank switch
        {
            GuildRank.F => "F",
            GuildRank.E => "E",
            GuildRank.D => "D",
            GuildRank.C => "C",
            GuildRank.B => "B",
            GuildRank.A => "A",
            GuildRank.S => "S",
            GuildRank.SS => "SS",
            GuildRank.SSS => "SSS",
            _ => "E",
        };

        /// <summary>
        /// Parse an Isekai rank suffix ("F".."SSS") back into a GuildRank.
        /// Returns false for anything unrecognised.
        /// </summary>
        public static bool TryParseRankSuffix(string suffix, out GuildRank rank)
        {
            switch (suffix)
            {
                case "F":   rank = GuildRank.F;   return true;
                case "E":   rank = GuildRank.E;   return true;
                case "D":   rank = GuildRank.D;   return true;
                case "C":   rank = GuildRank.C;   return true;
                case "B":   rank = GuildRank.B;   return true;
                case "A":   rank = GuildRank.A;   return true;
                case "S":   rank = GuildRank.S;   return true;
                case "SS":  rank = GuildRank.SS;  return true;
                case "SSS": rank = GuildRank.SSS; return true;
                default:    rank = GuildRank.F;   return false;
            }
        }

        /// <summary>
        /// Level band for a rank. Level is picked uniformly within [min, max].
        /// Kept consistent with IsekaiLeveling's internal RankLevelRanges.
        /// </summary>
        public static (int min, int max) GetLevelBand(this GuildRank rank) => rank switch
        {
            GuildRank.F   => (1, 5),
            GuildRank.E   => (6, 10),
            GuildRank.D   => (11, 17),
            GuildRank.C   => (18, 25),
            GuildRank.B   => (26, 50),
            GuildRank.A   => (51, 100),
            GuildRank.S   => (101, 200),
            GuildRank.SS  => (201, 400),
            // SSS is Arthur alone. The band's upper bound must cover
            // GuildRosterGenerator.ArthurLevel, otherwise ReassertRank sees him
            // as out-of-band on every load and regenerates him back down.
            GuildRank.SSS => (401, 800),
            _ => (1, 1),
        };

        /// <summary>
        /// Looks up the Isekai rank TraitDef. Returns null if IsekaiLeveling is
        /// unexpectedly missing (addon has it as a hard dep, but be defensive).
        /// </summary>
        public static TraitDef GetTraitDef(this GuildRank rank)
        {
            return DefDatabase<TraitDef>.GetNamedSilentFail("Isekai_Rank_" + rank.ToRankSuffix());
        }
    }
}
