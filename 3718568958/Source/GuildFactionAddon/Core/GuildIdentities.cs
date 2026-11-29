using UnityEngine;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Canonical identity for one Guild roster slot.
    /// Names are obfuscated homages to popular isekai/fantasy characters,
    /// chosen so each slot fits the rank's power level coherently.
    /// </summary>
    public class GuildIdentity
    {
        public string firstName;
        public string nickName;   // displayed as the middle/nick segment of NameTriple
        public string lastName;
        public Gender gender;
        public Color hairColor;
        public GuildRank rank;
        public bool isLeo;
        public bool isGuildMaster;
        public string flavor;     // short tagline shown in logs / future inspect strings

        public GuildIdentity(
            string firstName, string nickName, string lastName,
            Gender gender, Color hairColor, GuildRank rank,
            string flavor,
            bool isLeo = false, bool isGuildMaster = false)
        {
            this.firstName = firstName;
            this.nickName = nickName;
            this.lastName = lastName;
            this.gender = gender;
            this.hairColor = hairColor;
            this.rank = rank;
            this.flavor = flavor;
            this.isLeo = isLeo;
            this.isGuildMaster = isGuildMaster;
        }
    }

    /// <summary>
    /// The full 40-slot named hierarchy of the Adventurer's Guild.
    /// Slot index here MUST match GuildRankExtensions.RosterComposition slot index.
    /// </summary>
    public static class GuildIdentities
    {
        // ── Hair color palette ────────────────────────────────────────────
        public static readonly Color Blonde     = new Color(0.93f, 0.82f, 0.45f);
        public static readonly Color White      = new Color(0.95f, 0.93f, 0.88f);
        public static readonly Color Silver     = new Color(0.78f, 0.80f, 0.85f);
        public static readonly Color Black      = new Color(0.10f, 0.08f, 0.10f);
        public static readonly Color Brown      = new Color(0.36f, 0.22f, 0.14f);
        public static readonly Color Red        = new Color(0.62f, 0.18f, 0.14f);
        public static readonly Color Scarlet    = new Color(0.78f, 0.10f, 0.18f);
        public static readonly Color Pink       = new Color(0.95f, 0.55f, 0.70f);
        public static readonly Color Blue       = new Color(0.30f, 0.45f, 0.75f);
        public static readonly Color Purple     = new Color(0.45f, 0.30f, 0.55f);
        public static readonly Color GoldBrown  = new Color(0.65f, 0.45f, 0.20f);
        public static readonly Color Auburn     = new Color(0.50f, 0.25f, 0.15f);

        public static readonly GuildIdentity[] All = new GuildIdentity[]
        {
            // ── SSS — The Hero (slot 0) ──────────────────────────────────
            new GuildIdentity("Arthur", "Excalibur", "Excalibur", Gender.Male, Blonde, GuildRank.SSS,
                "the Holy Sword Hero", isLeo: true),

            // ── SS — Guild Master (slot 1, faction leader) ───────────────
            new GuildIdentity("Magnus", "the Sage", "Pendrak", Gender.Male, White, GuildRank.SS,
                "ageless wizard who founded the Guild", isGuildMaster: true),

            // ── S — Legendary Adventurers (slots 2-6) ────────────────────
            new GuildIdentity("Reinhardt", "Sword Saint", "Astraea", Gender.Male, Red, GuildRank.S,
                "the Sword Saint, peerless knight"),
            new GuildIdentity("Frierna", "the Slayer", "Elfheart", Gender.Female, Silver, GuildRank.S,
                "ancient elven archmage, slayer of the Demon King"),
            new GuildIdentity("Aizel", "Sword Princess", "Wallenheim", Gender.Female, Blonde, GuildRank.S,
                "the Sword Princess of the dungeon"),
            new GuildIdentity("Erzia", "Titania", "Scarletta", Gender.Female, Scarlet, GuildRank.S,
                "armor-knight queen, master of a hundred swords"),
            new GuildIdentity("Rudeus", "the Quagmire", "Greyrat", Gender.Male, Brown, GuildRank.S,
                "prodigy archmage with a second life"),

            // ── A — Strong Veterans (slots 7-12) ─────────────────────────
            new GuildIdentity("Bellrik", "Little Rookie", "Cranehart", Gender.Male, White, GuildRank.A,
                "rookie swordsman who climbed faster than anyone"),
            new GuildIdentity("Naofu", "Shield Hero", "Shieldwarden", Gender.Male, Black, GuildRank.A,
                "the Shield Hero who never draws a blade"),
            new GuildIdentity("Hadrik", "Goblin Slayer", "Helmoake", Gender.Male, Brown, GuildRank.A,
                "the helmeted goblin exterminator"),
            new GuildIdentity("Tania", "the Devil", "Degurech", Gender.Female, Blonde, GuildRank.A,
                "small tactical mage with a cold mind"),
            new GuildIdentity("Megrim", "Crimson Demon", "Crimsonblast", Gender.Female, Black, GuildRank.A,
                "explosion-only mage, eyepatched fanatic"),
            new GuildIdentity("Subarn", "the Looper", "Natsume", Gender.Male, Black, GuildRank.A,
                "hooded adventurer who returns from death"),

            // ── B — Competent Adventurers (slots 13-20) ──────────────────
            new GuildIdentity("Kazma", "the Trickster", "Satoh", Gender.Male, Brown, GuildRank.B,
                "lazy schemer who somehow keeps winning"),
            new GuildIdentity("Sterc", "Iron Heart", "Eisenhart", Gender.Male, Blonde, GuildRank.B,
                "young axeman, stronger than he thinks"),
            new GuildIdentity("Phern", "the Calm", "Goldenleaf", Gender.Female, Blonde, GuildRank.B,
                "quiet apprentice mage of an ancient teacher"),
            new GuildIdentity("Linna", "the Bandit Killer", "Inverse", Gender.Female, Red, GuildRank.B,
                "fiery sorceress with a temper to match"),
            new GuildIdentity("Holo", "Wisewolf", "Yoitsu", Gender.Female, GoldBrown, GuildRank.B,
                "wandering merchant with sharp wit"),
            new GuildIdentity("Eris", "the Wildcat", "Boreas", Gender.Female, Red, GuildRank.B,
                "swordsgirl noble, all instinct"),
            new GuildIdentity("Roxa", "Water Sage", "Migurd", Gender.Female, Purple, GuildRank.B,
                "demi-human water specialist"),
            new GuildIdentity("Mileena", "the Average", "Falor", Gender.Female, Silver, GuildRank.B,
                "self-described 'average' adventurer who is not"),

            // ── C — Average Adventurers (slots 21-28) ────────────────────
            new GuildIdentity("Cataryn", "the Villainess", "Claes", Gender.Female, Auburn, GuildRank.C,
                "noble exiled into adventuring"),
            new GuildIdentity("Mashel", "Iron Fist", "Burnedahl", Gender.Male, Black, GuildRank.C,
                "muscle-only fighter who hates magic"),
            new GuildIdentity("Anyx", "the Reader", "Forgar", Gender.Female, Pink, GuildRank.C,
                "small psychic girl, hides her talent"),
            new GuildIdentity("Beatris", "the Spirit", "Roswaal", Gender.Female, Blonde, GuildRank.C,
                "library-bound contractor mage"),
            new GuildIdentity("Rema", "Demon Maid", "Pearlsworth", Gender.Female, Blue, GuildRank.C,
                "oni-blooded maid swordswoman"),
            new GuildIdentity("Maple", "the Wall", "Tankheart", Gender.Female, Pink, GuildRank.C,
                "full-armor tank who refuses to take damage"),
            new GuildIdentity("Iruma", "the Demon Boy", "Suzaki", Gender.Male, Black, GuildRank.C,
                "kind-hearted boy with hidden lineage"),
            new GuildIdentity("Aqualyn", "Useless Goddess", "Faye", Gender.Female, Blue, GuildRank.C,
                "self-proclaimed priestess, mostly useless"),

            // ── D — Junior Adventurers (slots 29-34) ─────────────────────
            new GuildIdentity("Lloyd", "the Unaware", "Belvedere", Gender.Male, Brown, GuildRank.D,
                "calls himself the weakest, isn't"),
            new GuildIdentity("Darknessa", "the Crusader", "Holm", Gender.Female, Blonde, GuildRank.D,
                "armored crusader who enjoys taking hits"),
            new GuildIdentity("Shiro", "the Strategist", "Ezekiel", Gender.Male, Black, GuildRank.D,
                "glasses-wearing tactician of the back line"),
            new GuildIdentity("Touya", "the Otherworlder", "Mochizuki", Gender.Male, Brown, GuildRank.D,
                "summoned youth with a generic skill set"),
            new GuildIdentity("Hajiro", "Synergist", "Tachibana", Gender.Male, White, GuildRank.D,
                "half-changed wanderer of the lower depths"),
            new GuildIdentity("Yuna", "Bear Knight", "Beartooth", Gender.Female, Black, GuildRank.D,
                "girl in a bear hood, deceptively dangerous"),

            // ── E — Rookies (slots 35-37) ────────────────────────────────
            new GuildIdentity("Lugh", "Silent Step", "Tuath", Gender.Male, Blonde, GuildRank.E,
                "assassin trainee, barely passed the trials"),
            new GuildIdentity("Kaine", "Half-Blood", "Yashiro", Gender.Male, Black, GuildRank.E,
                "half-vampire wanderer, looking for purpose"),
            new GuildIdentity("Catto", "the Stray", "Hisashi", Gender.Male, Brown, GuildRank.E,
                "summoned with a cat-themed skill, regrets it"),

            // ── F — Trainees (slots 38-39) ───────────────────────────────
            new GuildIdentity("Slimo", "the Squelcher", "Tempen", Gender.Male, Blue, GuildRank.F,
                "weakest-class rookie, dreams of evolving"),
            new GuildIdentity("Kobato", "the New", "Iyo", Gender.Female, Black, GuildRank.F,
                "first day on the job"),
        };

        public static GuildIdentity Get(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= All.Length) return null;
            return All[slotIndex];
        }

        /// <summary>
        /// Resolve the slot index for a record whose slotIndex was not saved
        /// (legacy save migration). Walks the canonical composition and assigns
        /// the Nth occurrence of the matching rank.
        /// </summary>
        public static int ResolveSlotByRankOrder(GuildRank rank, int rankOccurrenceIndex)
        {
            int seen = 0;
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].rank == rank)
                {
                    if (seen == rankOccurrenceIndex) return i;
                    seen++;
                }
            }
            return -1;
        }
    }
}
