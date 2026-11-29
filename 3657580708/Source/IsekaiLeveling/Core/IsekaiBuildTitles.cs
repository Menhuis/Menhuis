using System;
using System.Collections.Generic;
using UnityEngine;

namespace IsekaiLeveling
{
    /// <summary>
    /// The Mushoku Tensei high ladder. The pawn's DEFINING stat value picks the rung.
    ///
    /// NUMBERING STARTS AT 1, NOT 0. The original ladder had Beginner, Intermediate and
    /// Advanced on rungs 0, 1 and 2; those were cut, and Disciple and Expert have since taken
    /// rungs 1 and 2 back. Rung 0 stays permanently vacant because the trait degree is written
    /// into every existing save: shifting the numbering would silently demote every titled
    /// pawn in every live colony and make RimWorld log a degree-not-found error for each one.
    /// One unused array slot is a cheap price for saves that keep loading as they did.
    /// </summary>
    public enum TitleTier
    {
        None = -1,
        Disciple = 1,
        Expert = 2,
        Saint = 3,
        King = 4,
        Emperor = 5,
        God = 6
    }

    /// <summary>
    /// Build titles: a name derived from the SHAPE of a pawn's stat allocation crossed with
    /// the MAGNITUDE of it. 100 allocated points into STR makes a Sword Saint; 800 makes a
    /// Sword God, without the pawn ever choosing a title.
    ///
    /// ONE NAME PER BUILD. Each archetype owns a single noun and only the rank word moves:
    /// Sword Saint, Sword King, Sword Emperor, Sword God.
    ///
    /// VITALITY DOES NOT PRODUCE A TITLE, and that is the most important rule here. VIT is a
    /// tax every build pays: a pawn needs it to survive at any level, so nearly every colonist
    /// ends up with it high. A "Tank" title therefore said nothing about who a pawn WAS — it
    /// would have been the most common title in the game while describing the fewest builds.
    /// Titles come from the EXPRESSIVE stats instead, the ones a player raises because of
    /// the character they want rather than because the pawn would die without them. Those
    /// five stats resolve to four identities, since INT and WIS are one axis: Magic.
    ///
    /// HYBRIDS EXIST, BUT ONLY THE FAMOUS ONES. Three pairs earn their own name because each
    /// is a distinct fantasy that neither half describes: a Warlord is not a swordsman who
    /// jogs, a Warmage is not a mage with a sword. Every other pair reads as its stronger
    /// half. INT and WIS count as ONE axis for this — they are both "casting" as far as a
    /// hybrid is concerned, so STR+INT and STR+WIS are equally a Warmage.
    ///
    /// TITLES ARE LIVE, NOT EARNED. They are recomputed from current stats, so a pawn who
    /// respecs out of INT stops being a Magic Saint. That is deliberately different from the
    /// <see cref="IsekaiTitleDef"/> achievements (Newcomer, Hero), which are permanent once
    /// earned. One says what you did; this says what you ARE right now.
    ///
    /// NO STAT BONUSES. A build title that buffed its own stats would be a feedback loop that
    /// rewards specialising for having specialised. The effects are social, carried by
    /// thoughts and opinion offsets. The two exceptions are flavour immunities granted
    /// elsewhere (fire for the body titles, cast-coma for the mind titles), read off the
    /// archetype's defining stats rather than granted here.
    /// </summary>
    public static class IsekaiBuildTitles
    {
        /// <summary>
        /// Allocated points needed in the DEFINING stat for each rung. Index 0 is the retired
        /// rung and is never returned; see the <see cref="TitleTier"/> note.
        ///
        /// Measured against allocated points, not raw stat values, so the base 5 every pawn
        /// starts with never counts toward a title.
        /// </summary>
        private static readonly int[] TierThresholds = { 0, 20, 50, 100, 200, 400, 800 };

        /// <summary>Rank words. Index 0 is a retired rung and is unreachable.</summary>
        private static readonly string[] TierWords =
            { "Beginner", "Disciple", "Expert", "Saint", "King", "Emperor", "God" };

        /// <summary>The lowest rung that exists: below this a pawn has no title at all.</summary>
        public const TitleTier LowestTier = TitleTier.Disciple;

        /// <summary>
        /// First rung that carries the Saint-and-above privileges: the bearing mood, the
        /// cast-coma immunity and the fire immunity. Named rather than spelled as a magic
        /// number because four separate files ask "is this pawn titled enough to matter".
        ///
        /// Disciple and Expert sit BELOW it deliberately. They are a name and nothing else —
        /// no mood, no buffs — which is what makes crossing into Saint feel like an event
        /// rather than the next entry on a ladder.
        /// </summary>
        public const TitleTier FirstDisciplineTier = TitleTier.Saint;

        /// <summary>
        /// The colour ramp: WHITE at Disciple, warming to gold at God. Red stays pinned at 255
        /// the whole way and only green and blue fall, so every rung is the same brightness
        /// and the ladder reads as one metal heating rather than as separate colours. God
        /// lands on #FFD919, the gold the rest of the mod already uses for its top tier.
        /// Index 0 is retired; it holds white so a stale degree can never render black.
        /// </summary>
        private static readonly string[] TierColors =
            { "#FFFFFF", "#FFFFFF", "#FFF9D9", "#FFF2B2", "#FFE98C", "#FFE04D", "#FFD919" };

        // ── Archetypes ──────────────────────────────────────────────────────────

        /// <summary>
        /// One build shape: the stat (or pair) that defines it and the noun it is known by.
        /// </summary>
        public class Archetype
        {
            public readonly string id;
            /// <summary>The stat that must lead for this title.</summary>
            public readonly IsekaiStatType primary;
            /// <summary>
            /// True when <see cref="primary"/> stands for the whole casting axis: Magic is
            /// the title for INT and for WIS alike, because they are one identity.
            /// </summary>
            public readonly bool primaryIsCaster;
            /// <summary>The stat that must keep pace for a hybrid. Null for a pure build.</summary>
            public readonly IsekaiStatType? secondary;
            /// <summary>
            /// True when <see cref="secondary"/> stands for the whole casting axis rather
            /// than one stat, so STR+INT and STR+WIS are both a Warmage.
            /// </summary>
            public readonly bool secondaryIsCaster;
            /// <summary>The noun: "Sword" in "Sword Saint". Never escalates; only the rank moves.</summary>
            public readonly string discipline;

            public Archetype(string id, IsekaiStatType primary, string discipline,
                             IsekaiStatType? secondary = null, bool secondaryIsCaster = false,
                             bool primaryIsCaster = false)
            {
                this.id = id;
                this.primary = primary;
                this.discipline = discipline;
                this.secondary = secondary;
                this.secondaryIsCaster = secondaryIsCaster;
                this.primaryIsCaster = primaryIsCaster;
            }

            public bool IsHybrid => secondary.HasValue;

            /// <summary>Does this archetype's leading half accept the given stat?</summary>
            public bool LeadsOn(IsekaiStatType stat)
                => primaryIsCaster ? IsCasterStat(stat) : primary == stat;

            /// <summary>
            /// Does this title's identity rest on the given stat? Used by the fire and
            /// cast-coma immunities, which key off STR/VIT and INT/WIS respectively, so a
            /// Warmage qualifies for both and a Stormcaller only for the second.
            /// </summary>
            public bool Involves(IsekaiStatType stat)
            {
                if (LeadsOn(stat)) return true;
                if (!secondary.HasValue) return false;
                if (secondaryIsCaster) return IsCasterStat(stat);
                return secondary.Value == stat;
            }
        }

        private const IsekaiStatType STR = IsekaiStatType.Strength;
        private const IsekaiStatType VIT = IsekaiStatType.Vitality;
        private const IsekaiStatType DEX = IsekaiStatType.Dexterity;
        private const IsekaiStatType INT = IsekaiStatType.Intelligence;
        private const IsekaiStatType WIS = IsekaiStatType.Wisdom;
        private const IsekaiStatType CHA = IsekaiStatType.Charisma;

        public static bool IsCasterStat(IsekaiStatType stat) => stat == INT || stat == WIS;

        /// <summary>
        /// Four pure titles and the three hybrids worth naming. Seven shapes across six rungs
        /// is 42 titles. Note the absence of any VIT entry — see the class summary.
        /// </summary>
        public static readonly List<Archetype> Archetypes = new List<Archetype>
        {
            // ── Pure: one stat (or one axis) carries the build ──────────────────
            new Archetype("Sword",  STR, "Sword"),
            new Archetype("Archer", DEX, "Archer"),
            // Magic covers INT *and* WIS. They are one identity, not two: a pawn who
            // shapes force with their mind is a mage whichever of the two they bought.
            // Splitting them gave WIS its own "Spirit" title that described the same
            // fantasy twice, and made INT+WIS look like a hybrid when it is just a mage.
            new Archetype("Magic",  INT, "Magic", primaryIsCaster: true),
            new Archetype("Voice",  CHA, "Voice"),

            // ── Hybrids: a second stat keeping pace, where the pair is its own fantasy ──
            new Archetype("Warlord",     STR, "Warlord",     DEX),
            new Archetype("Warmage",     STR, "Warmage",     INT, secondaryIsCaster: true),
            new Archetype("Stormcaller", DEX, "Stormcaller", INT, secondaryIsCaster: true),
        };

        /// <summary>
        /// The stats that can produce a title, in the fixed order that also breaks ties.
        /// VITALITY IS ABSENT ON PURPOSE — it is a survival tax rather than an identity.
        /// </summary>
        private static readonly IsekaiStatType[] TitleStats = { STR, DEX, INT, WIS, CHA };

        /// <summary>A second stat is "keeping pace" with the leader at this much of it.</summary>
        private const float HybridShare = 0.6f;

        private static Dictionary<string, Archetype> byId;

        public static Archetype ById(string id)
        {
            if (id == null) return null;
            if (byId == null)
            {
                byId = new Dictionary<string, Archetype>(Archetypes.Count);
                for (int i = 0; i < Archetypes.Count; i++)
                    byId[Archetypes[i].id] = Archetypes[i];
            }
            return byId.TryGetValue(id, out var a) ? a : null;
        }

        // ── Classification ──────────────────────────────────────────────────────

        /// <summary>Result of reading a pawn's build. <see cref="tier"/> is None when nothing qualifies.</summary>
        public struct BuildTitle
        {
            public Archetype archetype;
            public TitleTier tier;
            public bool Exists => archetype != null && tier != TitleTier.None;
        }

        /// <summary>
        /// Read a stat allocation and name the build.
        ///
        /// The highest of the five EXPRESSIVE stats leads. If the second-highest is at least
        /// 60% of it AND that pair has a name of its own, the pawn gets the hybrid title and
        /// its rung is read from the WEAKER of the two — so a Warlord Saint has genuinely
        /// bought both halves, and a hybrid always costs more than the pure title would.
        /// Otherwise the leader takes it outright.
        ///
        /// Works on ALLOCATED points (value minus the base 5), so the 5 every pawn starts
        /// with never counts and an unspent pawn is nothing at all.
        ///
        /// TIES ARE BROKEN BY A FIXED STAT ORDER, and that is not cosmetic. Classify runs on
        /// every rare tick and its result drives a trait swap, so an unbroken tie would let a
        /// pawn with two equal stats flip between titles forever, rewriting its trait and its
        /// titleTierChangedTick each time. STR, DEX, INT, WIS, CHA is the tiebreak.
        /// </summary>
        public static BuildTitle Classify(IsekaiStatAllocation stats)
        {
            var result = new BuildTitle { archetype = null, tier = TitleTier.None };
            if (stats == null) return result;

            int baseVal = IsekaiStatAllocation.BASE_STAT_VALUE;
            int bestValue = -1, secondValue = -1;
            IsekaiStatType bestStat = STR, secondStat = STR;

            for (int i = 0; i < TitleStats.Length; i++)
            {
                int value = Mathf.Max(0, ValueOf(stats, TitleStats[i]) - baseVal);
                // Strictly greater, so the earlier stat in TitleStats wins a tie.
                if (value > bestValue)
                {
                    secondValue = bestValue;
                    secondStat = bestStat;
                    bestValue = value;
                    bestStat = TitleStats[i];
                }
                else if (value > secondValue)
                {
                    secondValue = value;
                    secondStat = TitleStats[i];
                }
            }

            // Nothing invested far enough to be anything yet.
            if (bestValue < ThresholdFor(LowestTier)) return result;

            if (secondValue >= bestValue * HybridShare)
            {
                Archetype hybrid = FindHybrid(bestStat, secondStat);
                if (hybrid != null)
                {
                    TitleTier hybridTier = TierFor(secondValue);
                    if (hybridTier != TitleTier.None)
                    {
                        result.archetype = hybrid;
                        result.tier = hybridTier;
                        return result;
                    }
                    // The pair qualifies but the weaker half is below even Disciple, so it
                    // cannot carry a rung. Fall through to the pure title instead of
                    // leaving the pawn untitled.
                }
            }

            result.archetype = ForStat(bestStat);
            result.tier = result.archetype == null ? TitleTier.None : TierFor(bestValue);
            return result;
        }

        /// <summary>
        /// The stat this pawn has put the most into, with <paramref name="allocated"/> set to
        /// how many points that is above the base. Ties go to the earlier stat in TitleStats.
        /// VIT is not considered — it cannot name a build.
        /// </summary>
        public static IsekaiStatType LeadingStat(IsekaiStatAllocation stats, out int allocated)
        {
            allocated = 0;
            IsekaiStatType best = STR;
            if (stats == null) return best;

            int baseVal = IsekaiStatAllocation.BASE_STAT_VALUE;
            int bestValue = -1;
            for (int i = 0; i < TitleStats.Length; i++)
            {
                int value = Mathf.Max(0, ValueOf(stats, TitleStats[i]) - baseVal);
                if (value > bestValue)
                {
                    bestValue = value;
                    best = TitleStats[i];
                }
            }

            allocated = Mathf.Max(0, bestValue);
            return best;
        }

        private static int ValueOf(IsekaiStatAllocation stats, IsekaiStatType stat)
        {
            switch (stat)
            {
                case IsekaiStatType.Strength:     return stats.strength;
                case IsekaiStatType.Vitality:     return stats.vitality;
                case IsekaiStatType.Dexterity:    return stats.dexterity;
                case IsekaiStatType.Intelligence: return stats.intelligence;
                case IsekaiStatType.Wisdom:       return stats.wisdom;
                case IsekaiStatType.Charisma:     return stats.charisma;
                default:                          return 0;
            }
        }

        /// <summary>The pure archetype owned by a stat, or null if the stat names no title.</summary>
        public static Archetype ForStat(IsekaiStatType stat)
        {
            for (int i = 0; i < Archetypes.Count; i++)
                if (!Archetypes[i].IsHybrid && Archetypes[i].LeadsOn(stat)) return Archetypes[i];
            return null;
        }

        /// <summary>
        /// The hybrid named for an unordered pair of stats, or null if the pair has no name.
        /// The pair is unordered because which of the two happens to be higher should not
        /// change what the combination is called.
        /// </summary>
        public static Archetype FindHybrid(IsekaiStatType x, IsekaiStatType y)
        {
            for (int i = 0; i < Archetypes.Count; i++)
            {
                var arc = Archetypes[i];
                if (!arc.IsHybrid) continue;
                if (PairMatches(arc, x, y) || PairMatches(arc, y, x)) return arc;
            }
            return null;
        }

        private static bool PairMatches(Archetype arc, IsekaiStatType p, IsekaiStatType s)
        {
            if (!arc.LeadsOn(p)) return false;
            // A pair drawn from the SAME axis is not a hybrid — INT+WIS is just a mage.
            if (arc.secondaryIsCaster && IsCasterStat(p)) return false;
            return arc.secondaryIsCaster ? IsCasterStat(s) : arc.secondary.Value == s;
        }

        /// <summary>Highest rung the value clears, or None below the entry threshold.</summary>
        private static TitleTier TierFor(int value)
        {
            for (int i = TierThresholds.Length - 1; i >= (int)LowestTier; i--)
                if (value >= TierThresholds[i]) return (TitleTier)i;
            return TitleTier.None;
        }

        public static int ThresholdFor(TitleTier tier)
        {
            int i = (int)tier;
            return (i >= 0 && i < TierThresholds.Length) ? TierThresholds[i] : 0;
        }

        // ── Names ───────────────────────────────────────────────────────────────

        /// <summary>Compose the displayed title: always discipline then rank.</summary>
        public static string NameFor(Archetype archetype, TitleTier tier)
        {
            if (archetype == null || tier == TitleTier.None) return null;
            string rank = TierWord(tier);
            return rank == null ? null : $"{archetype.discipline} {rank}";
        }

        public static string NameFor(BuildTitle title) => NameFor(title.archetype, title.tier);

        /// <summary>Hex colour for a tier, warming toward gold. Used by the trait label patch.</summary>
        public static string ColorFor(TitleTier tier)
        {
            int i = (int)tier;
            return (i >= 0 && i < TierColors.Length) ? TierColors[i] : TierColors[0];
        }

        public static string TierWord(TitleTier tier)
        {
            int i = (int)tier;
            return (i >= 0 && i < TierWords.Length) ? TierWords[i] : null;
        }
    }
}
