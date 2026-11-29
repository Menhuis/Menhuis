using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.CharacterForge
{
    /// <summary>
    /// A complete description of a custom character, from hair colour to Isekai stats.
    ///
    /// EVERY FIELD IS OPTIONAL. Null (or an empty list) means "leave whatever generation
    /// produced", so a spec can be as small as one hair colour or as large as a fully
    /// authored hero. Defs are referenced by NAME, never by type, so an addon or a
    /// third-party mod can build specs without referencing any def classes at compile
    /// time; unknown names resolve to null with a warning rather than an exception.
    ///
    /// The spec is only data. Everything that ACTS on it lives in
    /// <see cref="IsekaiCharacterForge"/>, and the one behavioural promise is made there:
    /// a pawn built or edited through the forge is LOCKED, and every automatic system in
    /// this mod that rewrites pawns (raid ranking, role redistribution, second-chance stat
    /// generation, constellation auto-assign, the VPE psycast roll, Nation promotion)
    /// checks that lock and stands down. Authored characters stay authored.
    /// </summary>
    public class IsekaiCharacterSpec
    {
        // ── Generation (only read by Generate, ignored by Apply) ────────────────

        /// <summary>PawnKindDef name to generate from. Null: Mercenary_Elite, then Pirate.</summary>
        public string pawnKind;
        /// <summary>FactionDef name. Null: the first permanently hostile humanlike faction.
        /// The literal string "player" resolves to the player faction.</summary>
        public string faction;

        // ── Identity ────────────────────────────────────────────────────────────

        public string firstName;
        public string nickName;
        public string lastName;
        /// <summary>"Male" or "Female". Only respected at Generate time; RimWorld does not
        /// take kindly to reassigning a live pawn's gender under its body graphics.</summary>
        public string gender;
        public float? biologicalAgeYears;
        public float? chronologicalAgeYears;

        // ── Backstory ───────────────────────────────────────────────────────────

        public string childhood;
        public string adulthood;

        // ── Appearance ──────────────────────────────────────────────────────────

        public string hairDef;
        public Color? hairColor;
        public string beardDef;
        public string bodyType;
        public string headType;
        public string faceTattoo;
        public string bodyTattoo;
        /// <summary>Overrides the skin colour outright (genes and melanin stop mattering).</summary>
        public Color? skinColorOverride;

        // ── Traits and skills ───────────────────────────────────────────────────

        /// <summary>Traits to add. With <see cref="clearExistingTraits"/>, the pawn's rolled
        /// traits are removed first; Isekai rank and title traits are system-managed and are
        /// never cleared from here.</summary>
        public List<TraitSpec> traits;
        public bool clearExistingTraits;

        public List<SkillSpec> skills;

        // ── The Isekai layer ────────────────────────────────────────────────────

        public int? strength;
        public int? dexterity;
        public int? vitality;
        public int? intelligence;
        public int? wisdom;
        public int? charisma;

        /// <summary>
        /// Explicit level. When null and any stat above is set, the level is derived from
        /// the allocation the way every pawn's is, so stats and level can never disagree.
        /// The rank trait always follows the final level; rank is never set directly.
        /// </summary>
        public int? level;
        public int? xp;
        public int? availableStatPoints;

        /// <summary>Constellation treeClass ("Knight", "Mage", ...). Empty string clears.</summary>
        public string constellation;
        public string constellationSecondary;
        /// <summary>Star points to spend into the tree(s). Null: level / 5, the normal rate.</summary>
        public int? constellationPoints;

        /// <summary>
        /// An EXACT build preset: the node ids to unlock, verbatim, instead of letting the
        /// auto-spender walk the tree. This is what makes a captured character a shareable
        /// constellation build; requires <see cref="constellation"/> to name the tree the
        /// nodes belong to. When present, <see cref="constellationPoints"/> becomes the
        /// leftover unspent points (default 0).
        /// </summary>
        public List<string> constellationNodes;

        /// <summary>Run the build-title classifier after stats land. Default true.</summary>
        public bool skipTitleRefresh;

        /// <summary>
        /// Roll the VPE psycast rank bonus for this character (no-op without VPE). The lock
        /// normally suppresses that roll, so an authored caster opts in here instead of
        /// hoping the automatic system fires.
        /// </summary>
        public bool rollPsycastBonus;

        // ── Gear ────────────────────────────────────────────────────────────────

        public GearSpec weapon;
        public List<GearSpec> apparel;
        public bool clearExistingApparel;

        public int? inventorySilver;
        public List<GearSpec> inventoryItems;
    }

    public class TraitSpec
    {
        public string def;
        public int degree;
    }

    public class SkillSpec
    {
        public string def;
        public int level;
        /// <summary>0 none, 1 minor, 2 major.</summary>
        public int passion;
    }

    public class GearSpec
    {
        public string def;
        public string stuff;
        /// <summary>"Awful".."Legendary". Null keeps the crafted default.</summary>
        public string quality;
        public int count = 1;
    }

    /// <summary>
    /// A character shipped in XML. Addons declare one of these and call
    /// <c>IsekaiCharacterForge.Generate("MyMod_Arthur")</c>; the def is just a named
    /// carrier for a spec. See Defs/Misc/IsekaiCharacterExample.xml for the full schema
    /// written out as a commented example.
    /// </summary>
    public class IsekaiCharacterDef : Def
    {
        public IsekaiCharacterSpec spec = new IsekaiCharacterSpec();
    }
}
