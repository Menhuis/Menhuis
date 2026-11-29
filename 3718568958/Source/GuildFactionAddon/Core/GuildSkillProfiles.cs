using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Fighting style used to shape a pawn's vanilla skill spread.
    /// </summary>
    public enum GuildArchetype
    {
        Swordmaster, // melee specialist
        Tank,        // melee plus defensive trades
        Ranger,      // ranged specialist, outdoorsy
        Mage,        // caster: Intellectual-led, ranged-capable
        Assassin,    // hybrid melee/ranged striker
        Support,     // medic / priest / reader
        Merchant,    // social-led trader or noble
        Generalist   // no strong specialisation
    }

    /// <summary>
    /// Gives Guild pawns believable vanilla skill spreads.
    ///
    /// Previously Guild members kept whatever PawnGenerator happened to roll,
    /// so an SSS "Holy Sword Hero" could turn up with Melee 3 while the mod
    /// insisted he was the finest swordsman alive. Skills now come from two
    /// inputs: the pawn's Guild rank sets how high the numbers go, and their
    /// archetype decides which skills get the high numbers.
    ///
    /// Named roster members resolve an archetype from their canonical nickname,
    /// so each persona reads correctly — the Shield Hero tanks, the Crimson
    /// Demon casts, the Goblin Slayer shoots.
    /// </summary>
    public static class GuildSkillProfiles
    {
        /// <summary>
        /// Peak level for a rank's defining skill. Every other skill is a
        /// fraction of this, so the whole spread scales with rank together.
        /// </summary>
        public static int PrimaryLevelForRank(GuildRank rank)
        {
            switch (rank)
            {
                case GuildRank.SSS: return 20;
                case GuildRank.SS:  return 18;
                case GuildRank.S:   return 16;
                case GuildRank.A:   return 14;
                case GuildRank.B:   return 12;
                case GuildRank.C:   return 10;
                case GuildRank.D:   return 8;
                case GuildRank.E:   return 6;
                default:            return 4;
            }
        }

        // Weight of a skill relative to the rank's primary level.
        // 1.0 = the pawn's defining skill, 0.2 = incidental.
        private const float DefaultWeight = 0.2f;

        private static Dictionary<GuildArchetype, Dictionary<SkillDef, float>> _weights;

        private static Dictionary<SkillDef, float> WeightsFor(GuildArchetype archetype)
        {
            if (_weights == null) BuildWeights();
            return _weights.TryGetValue(archetype, out var w)
                ? w
                : _weights[GuildArchetype.Generalist];
        }

        // Built lazily rather than in a static initialiser: SkillDefOf fields
        // are only populated once defs finish loading.
        private static void BuildWeights()
        {
            _weights = new Dictionary<GuildArchetype, Dictionary<SkillDef, float>>
            {
                [GuildArchetype.Swordmaster] = new Dictionary<SkillDef, float>
                {
                    [SkillDefOf.Melee] = 1.00f,
                    [SkillDefOf.Shooting] = 0.55f,
                    [SkillDefOf.Crafting] = 0.45f,
                    [SkillDefOf.Construction] = 0.30f,
                    [SkillDefOf.Social] = 0.30f,
                },
                [GuildArchetype.Tank] = new Dictionary<SkillDef, float>
                {
                    [SkillDefOf.Melee] = 0.95f,
                    [SkillDefOf.Construction] = 0.60f,
                    [SkillDefOf.Medicine] = 0.45f,
                    [SkillDefOf.Shooting] = 0.40f,
                    [SkillDefOf.Crafting] = 0.35f,
                },
                [GuildArchetype.Ranger] = new Dictionary<SkillDef, float>
                {
                    [SkillDefOf.Shooting] = 1.00f,
                    [SkillDefOf.Melee] = 0.60f,
                    [SkillDefOf.Animals] = 0.55f,
                    [SkillDefOf.Plants] = 0.45f,
                    [SkillDefOf.Crafting] = 0.35f,
                },
                [GuildArchetype.Mage] = new Dictionary<SkillDef, float>
                {
                    [SkillDefOf.Intellectual] = 1.00f,
                    [SkillDefOf.Shooting] = 0.75f,
                    [SkillDefOf.Medicine] = 0.55f,
                    [SkillDefOf.Artistic] = 0.40f,
                    [SkillDefOf.Melee] = 0.35f,
                },
                [GuildArchetype.Assassin] = new Dictionary<SkillDef, float>
                {
                    [SkillDefOf.Melee] = 0.90f,
                    [SkillDefOf.Shooting] = 0.90f,
                    [SkillDefOf.Intellectual] = 0.50f,
                    [SkillDefOf.Medicine] = 0.40f,
                    [SkillDefOf.Crafting] = 0.35f,
                },
                [GuildArchetype.Support] = new Dictionary<SkillDef, float>
                {
                    [SkillDefOf.Medicine] = 1.00f,
                    [SkillDefOf.Social] = 0.85f,
                    [SkillDefOf.Intellectual] = 0.60f,
                    [SkillDefOf.Cooking] = 0.50f,
                    [SkillDefOf.Shooting] = 0.40f,
                    [SkillDefOf.Melee] = 0.35f,
                },
                [GuildArchetype.Merchant] = new Dictionary<SkillDef, float>
                {
                    [SkillDefOf.Social] = 1.00f,
                    [SkillDefOf.Intellectual] = 0.70f,
                    [SkillDefOf.Crafting] = 0.50f,
                    [SkillDefOf.Cooking] = 0.40f,
                    [SkillDefOf.Melee] = 0.40f,
                    [SkillDefOf.Shooting] = 0.40f,
                },
                [GuildArchetype.Generalist] = new Dictionary<SkillDef, float>
                {
                    [SkillDefOf.Melee] = 0.60f,
                    [SkillDefOf.Shooting] = 0.60f,
                    [SkillDefOf.Construction] = 0.40f,
                    [SkillDefOf.Crafting] = 0.40f,
                    [SkillDefOf.Cooking] = 0.35f,
                    [SkillDefOf.Plants] = 0.35f,
                    [SkillDefOf.Social] = 0.35f,
                },
            };
        }

        /// <summary>
        /// Overwrite a pawn's vanilla skills to match their rank and archetype.
        /// Skills disabled by the pawn's backstory are skipped — RimWorld shows
        /// those as incapable no matter what value is stored.
        /// </summary>
        public static void ApplySkills(Pawn pawn, GuildRank rank, GuildArchetype archetype)
        {
            if (pawn?.skills?.skills == null) return;

            int primary = PrimaryLevelForRank(rank);
            var weights = WeightsFor(archetype);

            var records = pawn.skills.skills;
            for (int i = 0; i < records.Count; i++)
            {
                var rec = records[i];
                if (rec == null || rec.TotallyDisabled) continue;

                float weight = weights.TryGetValue(rec.def, out var w) ? w : DefaultWeight;

                int level = Mathf.RoundToInt(primary * weight) + Rand.RangeInclusive(-1, 1);
                rec.Level = Mathf.Clamp(level, 0, 20);
                rec.xpSinceLastLevel = 0f;

                // Passions advertise the specialisation in the UI, and let a
                // recruited member keep growing along their theme.
                rec.passion = weight >= 0.90f ? Passion.Major
                            : weight >= 0.50f ? Passion.Minor
                            : Passion.None;
            }
        }

        // ── Named roster personas ────────────────────────────────────────
        //
        // Keyed by canonical nickname (unique per slot), which keeps
        // GuildIdentities untouched and readable. Unlisted names fall back to
        // Generalist.
        private static readonly Dictionary<string, GuildArchetype> ArchetypeByNickname =
            new Dictionary<string, GuildArchetype>
            {
                // SSS / SS
                ["Excalibur"]         = GuildArchetype.Swordmaster, // Holy Sword Hero
                ["the Sage"]          = GuildArchetype.Mage,        // ageless wizard

                // S
                ["Sword Saint"]       = GuildArchetype.Swordmaster,
                ["the Slayer"]        = GuildArchetype.Mage,        // elven archmage
                ["Sword Princess"]    = GuildArchetype.Swordmaster,
                ["Titania"]           = GuildArchetype.Swordmaster, // hundred swords
                ["the Quagmire"]      = GuildArchetype.Mage,        // prodigy archmage

                // A
                ["Little Rookie"]     = GuildArchetype.Swordmaster,
                ["Shield Hero"]       = GuildArchetype.Tank,        // never draws a blade
                ["Goblin Slayer"]     = GuildArchetype.Ranger,      // exterminator
                ["the Devil"]         = GuildArchetype.Mage,        // tactical mage
                ["Crimson Demon"]     = GuildArchetype.Mage,        // explosion-only
                ["the Looper"]        = GuildArchetype.Assassin,

                // B
                ["the Trickster"]     = GuildArchetype.Assassin,
                ["Iron Heart"]        = GuildArchetype.Swordmaster, // axeman
                ["the Calm"]          = GuildArchetype.Mage,
                ["the Bandit Killer"] = GuildArchetype.Mage,        // sorceress
                ["Wisewolf"]          = GuildArchetype.Merchant,
                ["the Wildcat"]       = GuildArchetype.Swordmaster,
                ["Water Sage"]        = GuildArchetype.Mage,
                ["the Average"]       = GuildArchetype.Generalist,

                // C
                ["the Villainess"]    = GuildArchetype.Merchant,    // exiled noble
                ["Iron Fist"]         = GuildArchetype.Swordmaster, // hates magic
                ["the Reader"]        = GuildArchetype.Support,     // psychic
                ["the Spirit"]        = GuildArchetype.Mage,
                ["Demon Maid"]        = GuildArchetype.Swordmaster,
                ["the Wall"]          = GuildArchetype.Tank,
                ["the Demon Boy"]     = GuildArchetype.Support,
                ["Useless Goddess"]   = GuildArchetype.Support,     // priestess

                // D
                ["the Unaware"]       = GuildArchetype.Swordmaster,
                ["the Crusader"]      = GuildArchetype.Tank,
                ["the Strategist"]    = GuildArchetype.Mage,        // back-line tactician
                ["the Otherworlder"]  = GuildArchetype.Generalist,
                ["Synergist"]         = GuildArchetype.Assassin,
                ["Bear Knight"]       = GuildArchetype.Ranger,

                // E
                ["Silent Step"]       = GuildArchetype.Assassin,
                ["Half-Blood"]        = GuildArchetype.Swordmaster,
                ["the Stray"]         = GuildArchetype.Generalist,

                // F
                ["the Squelcher"]     = GuildArchetype.Generalist,
                ["the New"]           = GuildArchetype.Generalist,
            };

        public static GuildArchetype ArchetypeFor(GuildIdentity identity)
        {
            if (identity?.nickName == null) return GuildArchetype.Generalist;
            return ArchetypeByNickname.TryGetValue(identity.nickName, out var a)
                ? a
                : GuildArchetype.Generalist;
        }

        // Unnamed Guild adventurers — raid members, visitor groups, traders and
        // duel challengers — get a fighting style rolled from this pool rather
        // than a persona. Weighted toward the front-line styles.
        private static readonly GuildArchetype[] CombatArchetypes =
        {
            GuildArchetype.Swordmaster, GuildArchetype.Swordmaster,
            GuildArchetype.Ranger,      GuildArchetype.Ranger,
            GuildArchetype.Assassin,
            GuildArchetype.Tank,
            GuildArchetype.Mage,
        };

        public static GuildArchetype RandomCombatArchetype()
        {
            return CombatArchetypes[Rand.Range(0, CombatArchetypes.Length)];
        }
    }
}
