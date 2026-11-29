using System;
using System.Collections.Generic;
using HarmonyLib;
using IsekaiLeveling;
using IsekaiLeveling.Forge;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Generates the 40-pawn Guild roster once per world.
    /// All pawns become world pawns belonging to the Guild faction so they are
    /// available for visits, quests, and recruitment.
    /// </summary>
    public static class GuildRosterGenerator
    {
        // PawnKindDef names defined in Defs/PawnKindDefs/GuildAdventurerKinds.xml.
        // One kind per rank so combatPower and gear quality scale with rank.
        private static readonly Dictionary<GuildRank, string> KindByRank = new Dictionary<GuildRank, string>
        {
            { GuildRank.F,   "GuildFaction_Adventurer_F" },
            { GuildRank.E,   "GuildFaction_Adventurer_E" },
            { GuildRank.D,   "GuildFaction_Adventurer_D" },
            { GuildRank.C,   "GuildFaction_Adventurer_C" },
            { GuildRank.B,   "GuildFaction_Adventurer_B" },
            { GuildRank.A,   "GuildFaction_Adventurer_A" },
            { GuildRank.S,   "GuildFaction_Adventurer_S" },
            { GuildRank.SS,  "GuildFaction_Adventurer_SS" },
            { GuildRank.SSS, "GuildFaction_Adventurer_SSS" },
        };

        /// <summary>
        /// Build all 40 Guild members, register them as world pawns, and record them.
        /// </summary>
        public static void GenerateRoster(Faction guildFaction, GuildRosterWorldComponent registry)
        {
            if (guildFaction == null || registry == null) return;

            int generated = 0;
            int failed = 0;

            for (int slot = 0; slot < GuildRankExtensions.RosterComposition.Length; slot++)
            {
                var rank = GuildRankExtensions.RosterComposition[slot];
                var identity = GuildIdentities.Get(slot);
                bool isLeo = identity?.isLeo ?? (slot == 0);
                bool isGuildMaster = identity?.isGuildMaster ?? (slot == 1);

                // Sanity: the identity table's rank must agree with the slot's rank.
                if (identity != null && identity.rank != rank)
                {
                    Log.Warning($"{GuildFactionMod.LogPrefix} Identity slot {slot} ({identity.firstName}) " +
                                $"is rank {identity.rank} but composition expects {rank}. Using composition rank.");
                }

                try
                {
                    var pawn = GenerateMember(rank, guildFaction, isLeo, identity?.gender ?? Gender.None);
                    if (pawn == null) { failed++; continue; }

                    // Arthur (slot 0): STR + DEX + VIT bruiser build, pinned to
                    // ArthurLevel rather than a random roll in the SSS band.
                    // Magnus (slot 1): VIT + WIS-biased sage build.
                    // Other 38 members: vanilla uniform distribution.
                    ApplyIsekaiRankAndLevel(
                        pawn, rank,
                        BiasForSlot(isLeo, isGuildMaster),
                        isLeo ? ArthurLevel : (int?)null);

                    // NOTE: We deliberately do NOT clear pawn ideology here.
                    // With Ideology DLC active, RimWorld guarantees every
                    // humanlike pawn has an ideo on save/load. Stripping it
                    // (or stripping the faction's primary ideo) caused vanilla
                    // to spam "no ideo set; assigning fallback" warnings every
                    // load and re-roll a random ideology each reload.
                    // The Guild keeps its classicIdeo=true generated ideology
                    // and all members stay aligned with it.

                    // Apply canonical identity (name, hair, etc.). For Leo this
                    // also sets the Arthur Excalibur NameTriple + blonde hair.
                    ApplyIdentity(pawn, identity);

                    // Replace whatever the generator rolled with the uniform Guild kit.
                    EquipUniformGear(pawn, rank);

                    // Persona skills. The spawn postfix already gave this pawn a
                    // random combat style; overwrite it with the archetype that
                    // matches the named character occupying this slot.
                    ApplyPersonaSkills(pawn, rank, identity);

                    // Arthur (slot 0, SSS) always wields Excalibur — Legendary,
                    // refined to +10. The custom name persists via the registry.
                    if (isLeo) EquipExcalibur(pawn);

                    if (isGuildMaster && guildFaction.leader == null)
                    {
                        guildFaction.leader = pawn;
                    }

                    // Safety net: reassert the target rank LAST so nothing that ran
                    // during generation (Isekai postfixes, random trait rolling,
                    // level-cap re-derivation) can leave the pawn on a lower rank.
                    ReassertRank(pawn, rank, isLeo, isGuildMaster);

                    // Park the pawn in the world pawn pool so it persists and can
                    // be pulled into visits/quests/caravans/recruits.
                    if (!Find.WorldPawns.Contains(pawn))
                    {
                        Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
                    }

                    var newRecord = new GuildMemberRecord(pawn, rank, isLeo, isGuildMaster, slot);
                    // Bias and persona skills were both applied at generation
                    // time above — stamp the record so the heal pass doesn't
                    // redo either on the next load.
                    MarkBiasApplied(newRecord);
                    newRecord.skillProfileVersion = CurrentSkillProfileVersion;
                    registry.RegisterMember(newRecord);
                    generated++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Log.Warning($"{GuildFactionMod.LogPrefix} Failed to generate roster slot {slot} (rank {rank}): {ex.Message}");
                }
            }

            // (Faction-level ideology is left untouched — see note above on
            // why we no longer strip ideos from pawns or factions.)

            var leo = registry.GetLeo();
            var gm = registry.GetGuildMaster();
            string leoName = leo?.savedName ?? "<missing>";
            string gmName = gm?.savedName ?? "<missing>";
            Log.Message(
                $"{GuildFactionMod.LogPrefix} Generated {generated} Guild members " +
                $"(Hero [SSS]: {leoName}, Guild Master [SS]: {gmName})" +
                (failed > 0 ? $" — {failed} slot(s) failed." : string.Empty));
        }

        private static Pawn GenerateMember(GuildRank rank, Faction guildFaction, bool isLeo, Gender fixedGender)
        {
            if (!KindByRank.TryGetValue(rank, out var kindDefName)) return null;
            var kindDef = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindDefName);
            if (kindDef == null)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Missing PawnKindDef: {kindDefName}");
                return null;
            }

            var req = new PawnGenerationRequest(
                kind: kindDef,
                faction: guildFaction,
                context: PawnGenerationContext.NonPlayer,
                tile: -1,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: false,
                canGeneratePawnRelations: !isLeo, // keep Leo unentangled so he's pristine
                mustBeCapableOfViolence: true,
                colonistRelationChanceFactor: 0f,
                forceAddFreeWarmLayerIfNeeded: false,
                allowGay: true,
                allowPregnant: false,
                allowFood: true,
                allowAddictions: false,
                inhabitant: false,
                certainlyBeenInCryptosleep: false,
                forceRedressWorldPawnIfFormerColonist: false,
                worldPawnFactionDoesntMatter: false,
                biocodeWeaponChance: 0f,
                biocodeApparelChance: 0f,
                extraPawnForExtraRelationChance: null,
                relationWithExtraPawnChanceFactor: 0f,
                validatorPreGear: null,
                validatorPostGear: null);

            // Force gender so the canonical identity matches visually.
            if (fixedGender != Gender.None)
            {
                req.FixedGender = fixedGender;
            }

            return PawnGenerator.GeneratePawn(req);
        }

        // ── Stat bias profiles ───────────────────────────────────────
        //
        // Stat index layout in DistributeStatsForLevel:
        //   0 = strength, 1 = dexterity, 2 = vitality,
        //   3 = intelligence, 4 = wisdom, 5 = charisma
        //
        // Profiles bias ~BiasShare of total points toward the listed indices,
        // with the rest spread uniformly. Arthur is the canonical sword hero
        // (STR + DEX); Magnus is the seasoned Guild Master, durable and wise
        // (VIT + WIS). The remaining 35% still hits all stats so even biased
        // pawns aren't one-dimensional.

        private const float BiasShare = 0.65f;
        private static readonly int[] BiasArthur = { 0, 1, 2 }; // STR + DEX + VIT
        private static readonly int[] BiasMagnus = { 2, 4 };    // VIT + WIS

        /// <summary>
        /// Arthur is pinned to a fixed level rather than rolled inside the SSS
        /// band — he's the singular hero of the setting, so his power level is
        /// authored, not random. Must stay within GuildRank.SSS's level band or
        /// ReassertRank will treat him as out-of-band and regenerate him.
        /// </summary>
        public const int ArthurLevel = 800;

        /// <summary>
        /// Revision of the bias/level profile. Bump this whenever the favored
        /// stats or ArthurLevel change; existing saves re-apply once on load.
        ///   1 = Arthur STR+DEX, rolled level. Magnus VIT+WIS.
        ///   2 = Arthur STR+DEX+VIT at fixed level 800. Magnus unchanged.
        /// </summary>
        public const int CurrentBiasVersion = 2;

        /// <summary>
        /// Revision of the vanilla skill profiles. Bump to re-apply persona
        /// skills to every roster member on existing saves.
        ///   1 = rank-scaled archetype spreads (Melee/Shooting/etc.)
        /// </summary>
        public const int CurrentSkillProfileVersion = 1;

        private static int[] BiasForSlot(bool isLeo, bool isGuildMaster)
        {
            if (isLeo) return BiasArthur;
            if (isGuildMaster) return BiasMagnus;
            return null;
        }

        /// <summary>
        /// One-shot migration: if this record's pawn (Arthur or Magnus) hasn't
        /// had the current canonical profile applied (record.statsBiasVersion),
        /// forcibly redistribute their stats with the role's favored profile
        /// at the same level, then flip the flag so future loads skip.
        ///
        /// Bypasses any "looks already biased" heuristic — flag is the source
        /// of truth. This guarantees existing saves get the bias exactly
        /// once, even if some other system (recruitment, level-up auto-
        /// distribute, etc.) had previously flattened the distribution.
        /// </summary>
        public static void MigrateStatBiasForCanonicalRoles(GuildMemberRecord record)
        {
            if (record == null) return;
            if (record.statsBiasVersion >= CurrentBiasVersion) return;

            int[] favored = BiasForSlot(record.isLeo, record.isGuildMaster);
            if (favored == null)
            {
                // Not Leo/Master — nothing to migrate, but stamp the version so
                // we don't keep checking on every load.
                record.statsBiasVersion = CurrentBiasVersion;
                return;
            }

            var pawn = record.pawn;
            if (pawn == null || pawn.Dead) return;

            var comp = IsekaiComponent.GetCached(pawn);
            if (comp?.stats == null) return;

            // Arthur is pinned to his authored level; Magnus keeps whatever
            // level he already has and only gets his stats re-weighted.
            var band = record.rank.GetLevelBand();
            int targetLevel = record.isLeo
                ? UnityEngine.Mathf.Clamp(ArthurLevel, band.min, band.max)
                : (comp.currentLevel > 0 ? comp.currentLevel : 1);

            try
            {
                DistributeStatsForLevel(comp.stats, targetLevel, favored);
                comp.currentLevel = targetLevel;
                comp.currentXP = 0;
                comp.statsInitialized = true;
                comp.traitsRolled = true;

                record.statsBiasVersion = CurrentBiasVersion;
                Log.Message($"{GuildFactionMod.LogPrefix} Applied stat bias v{CurrentBiasVersion} to {pawn.LabelShortCap} (level {targetLevel}, favored={string.Join(",", favored)}).");
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} MigrateStatBias failed for {pawn?.LabelShortCap}: {ex.Message}");
            }
        }

        /// <summary>
        /// Mark the record as already biased without doing the redistribution.
        /// Used at fresh-generation time — the bias is applied via
        /// ApplyIsekaiRankAndLevel(...favored), so the migration shouldn't
        /// then redo it on the next load.
        /// </summary>
        public static void MarkBiasApplied(GuildMemberRecord record)
        {
            if (record != null) record.statsBiasVersion = CurrentBiasVersion;
        }

        private static void ApplyIsekaiRankAndLevel(Pawn pawn, GuildRank rank, int[] favored = null, int? fixedLevel = null)
        {
            // Assign the Isekai rank trait via the base mod's canonical API.
            try
            {
                PawnStatGenerator.AssignRankTrait(pawn, rank.ToRankSuffix());
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} AssignRankTrait failed for {pawn?.LabelShortCap} ({rank}): {ex.Message}");
            }

            var comp = IsekaiComponent.GetCached(pawn);
            if (comp == null) return;

            // Pick a target level inside OUR rank's band. We distribute stats
            // ourselves rather than calling IsekaiLeveling's GenerateStatsForRank,
            // because that helper uses its own internal level table where SSS
            // can roll up to level 9999 — producing thousands of stat points
            // even when our band caps SSS at 600.
            var band = rank.GetLevelBand();
            int targetLevel = fixedLevel.HasValue
                ? UnityEngine.Mathf.Clamp(fixedLevel.Value, band.min, band.max)
                : Rand.RangeInclusive(band.min, band.max);

            DistributeStatsForLevel(comp.stats, targetLevel, favored);

            comp.currentLevel = targetLevel;
            comp.currentXP = 0;
            comp.statsInitialized = true;
            comp.traitsRolled = true;
        }

        /// <summary>
        /// Reset the stat allocation to base values, then randomly distribute
        /// (targetLevel - 1) * SkillPointsPerLevel points across the 6 stats,
        /// respecting the per-stat MaxStatCap. Mirrors IsekaiLeveling's
        /// InitializeWithStartingLevel logic but lives here so the Guild addon
        /// is in full control of the level/point relationship.
        ///
        /// If <paramref name="favored"/> is non-null, ~BiasShare of points
        /// land on one of the favored stat indices (picked uniformly within
        /// the favored set), and the remaining ~35% spread uniformly across
        /// all six stats — so biased pawns lean hard toward their archetype
        /// without being entirely one-dimensional.
        /// </summary>
        private static void DistributeStatsForLevel(IsekaiStatAllocation stats, int targetLevel, int[] favored = null)
        {
            if (stats == null) return;

            // Reset to base.
            stats.strength     = IsekaiStatAllocation.BASE_STAT_VALUE;
            stats.dexterity    = IsekaiStatAllocation.BASE_STAT_VALUE;
            stats.vitality     = IsekaiStatAllocation.BASE_STAT_VALUE;
            stats.intelligence = IsekaiStatAllocation.BASE_STAT_VALUE;
            stats.wisdom       = IsekaiStatAllocation.BASE_STAT_VALUE;
            stats.charisma     = IsekaiStatAllocation.BASE_STAT_VALUE;
            stats.availableStatPoints = 0;

            int spp = IsekaiMod.Settings?.SkillPointsPerLevel ?? 1;
            int totalPoints = Math.Max(0, (targetLevel - 1) * spp);
            if (totalPoints <= 0) return;

            int maxStatValue = IsekaiStatAllocation.GetEffectiveMaxStat();
            int[] vals = { stats.strength, stats.dexterity, stats.vitality,
                           stats.intelligence, stats.wisdom, stats.charisma };

            bool hasBias = favored != null && favored.Length > 0;

            int remaining = totalPoints;
            int safetyCounter = totalPoints * 4; // bail-out so a saturated favored set can't hang
            while (remaining > 0 && safetyCounter-- > 0)
            {
                int idx;
                if (hasBias && Rand.Chance(BiasShare))
                {
                    idx = favored[Rand.RangeInclusive(0, favored.Length - 1)];
                    // If the favored stat is capped, fall through to a uniform pick
                    // so we don't waste the iteration on a capped slot.
                    if (vals[idx] >= maxStatValue) idx = Rand.RangeInclusive(0, 5);
                }
                else
                {
                    idx = Rand.RangeInclusive(0, 5);
                }

                if (vals[idx] < maxStatValue)
                {
                    vals[idx]++;
                    remaining--;
                }
                else
                {
                    bool anyOpen = false;
                    for (int i = 0; i < 6; i++)
                    {
                        if (vals[i] < maxStatValue) { anyOpen = true; break; }
                    }
                    if (!anyOpen) break;
                }
            }

            stats.strength     = vals[0];
            stats.dexterity    = vals[1];
            stats.vitality     = vals[2];
            stats.intelligence = vals[3];
            stats.wisdom       = vals[4];
            stats.charisma     = vals[5];
        }

        /// <summary>
        /// Canonical identity for any roster slot. Sets NameTriple + hair color
        /// and refreshes the render cache. Safe to call repeatedly (idempotent).
        /// Used by both fresh generation and save-migration heal passes.
        /// </summary>
        public static void ApplyIdentity(Pawn pawn, GuildIdentity identity)
        {
            if (pawn == null || identity == null) return;

            try
            {
                if (!(pawn.Name is NameTriple nt) ||
                    nt.First != identity.firstName ||
                    nt.Last != identity.lastName ||
                    nt.Nick != identity.nickName)
                {
                    pawn.Name = new NameTriple(identity.firstName, identity.nickName, identity.lastName);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Failed to set identity name for {pawn.LabelShortCap}: {ex.Message}");
            }

            if (pawn.story != null)
            {
                try { pawn.story.HairColor = identity.hairColor; }
                catch (Exception ex)
                {
                    Log.Warning($"{GuildFactionMod.LogPrefix} Failed to set hair color for {pawn.LabelShortCap}: {ex.Message}");
                }
            }

            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        /// <summary>
        /// Legacy entry point kept for save-migration callers. Delegates to the
        /// unified ApplyIdentity using the slot-0 (Leo / Arthur Excalibur) identity.
        /// </summary>
        public static void HealLeoIdentity(Pawn pawn)
        {
            ApplyIdentity(pawn, GuildIdentities.Get(0));
        }

        // ── Uniform gear ─────────────────────────────────────────────

        // Standard Guild grey, used for any apparel that supports CompColorable.
        private static readonly UnityEngine.Color GuildGrey = new UnityEngine.Color(0.45f, 0.46f, 0.50f);

        /// <summary>
        /// Strip random apparel and dress every Guild member in the canonical
        /// uniform: plasteel flak vest + plasteel flak pants (naturally grey),
        /// a grey wool shirt underneath, and — for A-rank and above — a grey
        /// duster as a "cape" silhouette. Quality scales with rank. No hat.
        /// Safe to call on any rank; idempotent (re-applying replaces gear).
        /// </summary>
        public static void EquipUniformGear(Pawn pawn, GuildRank rank)
        {
            if (pawn?.apparel == null) return;
            if (pawn.Dead) return;

            try
            {
                pawn.apparel.DestroyAll();

                var quality = QualityForRank(rank);

                // Stuff preference: PLASTEEL only for the legendary tier (SS/SSS),
                // STEEL for everyone else — keeps the look medieval-friendly while
                // still distinguishing elite ranks. Falls back through any material
                // that exists, so the Guild never spawns truly naked.
                ThingDef armorStuff = (rank >= GuildRank.SS)
                    ? FirstAvailable("Plasteel", "Steel", "Leather_Plain", "WoolSheep", "Cloth")
                    : FirstAvailable("Steel", "Plasteel", "Leather_Plain", "WoolSheep", "Cloth");

                ThingDef clothStuff = FirstAvailable("WoolSheep", "Cloth", "Leather_Plain");

                // Base layer: grey shirt (visual under the armor — works at every
                // tech level since BasicShirt + WoolSheep/Cloth ship with vanilla).
                var shirtDef = FirstAvailableApparel("Apparel_BasicShirt", "Apparel_CollarShirt");
                if (shirtDef != null && clothStuff != null)
                    EquipApparel(pawn, shirtDef, clothStuff, quality, recolor: true);

                // Torso armor: prefer Royalty's PlateArmor (medieval-friendly,
                // looks great in industrial too), then flak vest, then armor vest.
                var torsoDef = FirstAvailableApparel(
                    "Apparel_PlateArmor",  // Royalty — looks like plate at any tech
                    "Apparel_FlakVest",    // Vanilla industrial
                    "Apparel_ArmorVest");  // Vanilla pre-industrial fallback
                if (torsoDef != null && armorStuff != null)
                    EquipApparel(pawn, torsoDef, armorStuff, quality, recolor: false);

                // Legs: flak pants (look generic enough); medieval fallback to plain pants.
                var legsDef = FirstAvailableApparel("Apparel_FlakPants", "Apparel_Pants");
                if (legsDef != null && armorStuff != null)
                    EquipApparel(pawn, legsDef, armorStuff, quality, recolor: false);

                // Outer layer for elites — A-rank and above get a grey duster.
                if (rank >= GuildRank.A)
                {
                    var dusterDef = FirstAvailableApparel("Apparel_Duster");
                    if (dusterDef != null && clothStuff != null)
                        EquipApparel(pawn, dusterDef, clothStuff, quality, recolor: true);
                }

                // Deliberately no headgear — the request is to keep faces clean.
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} EquipUniformGear({rank}) failed for {pawn?.LabelShortCap}: {ex.Message}");
            }
        }

        // ── Hero's signature weapon: Excalibur ───────────────────────

        private const string ExcaliburName = "Excalibur";

        /// <summary>
        /// Equip Arthur with his canonical sword: a Royalty monosword (or
        /// vanilla longsword as fallback), Legendary quality, refined to +10
        /// via IsekaiLeveling's forge system, registered with the custom name
        /// "Excalibur" so it renders as "Excalibur +10" instead of the def
        /// label. Idempotent — won't replace the sword if Arthur already
        /// holds a registered Excalibur.
        /// </summary>
        public static void EquipExcalibur(Pawn arthur)
        {
            if (arthur?.equipment == null || arthur.Dead) return;

            // Already wielding Excalibur? Nothing to do.
            var primary = arthur.equipment.Primary;
            if (primary != null)
            {
                var registry = NamedWeaponsRegistry.Get();
                if (registry != null
                    && registry.TryGetName(primary.thingIDNumber, out var existing)
                    && existing == ExcaliburName)
                {
                    return;
                }
            }

            var swordDef = FirstAvailable("MeleeWeapon_MonoSword",   // Royalty
                                          "MeleeWeapon_LongSword");  // Vanilla fallback
            if (swordDef == null) return;

            ThingDef stuff = swordDef.MadeFromStuff
                ? FirstAvailable("Plasteel", "Steel")
                : null;

            try
            {
                if (arthur.equipment.Primary != null)
                    arthur.equipment.DestroyEquipment(arthur.equipment.Primary);

                var sword = (ThingWithComps)ThingMaker.MakeThing(swordDef, stuff);

                sword.TryGetComp<CompQuality>()
                    ?.SetQuality(QualityCategory.Legendary, ArtGenerationContext.Outsider);

                var forge = sword.TryGetComp<CompForgeEnhancement>();
                if (forge != null)
                {
                    forge.refinementLevel = 10;
                    // ThingMaker filled HitPoints against the BASE maximum. +10 multiplies
                    // MaxHitPoints by 6.5, so without this Excalibur is handed to Arthur
                    // at ~15% condition — a legendary blade that looks about to snap.
                    IsekaiLeveling.Forge.ForgeUtility.FillToMaxCondition(sword);
                }

                arthur.equipment.AddEquipment(sword);

                NamedWeaponsRegistry.Get()?.Register(sword, ExcaliburName);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} EquipExcalibur failed for {arthur.LabelShortCap}: {ex.Message}");
            }
        }

        /// <summary>
        /// Give a named roster member the vanilla skill spread of their persona
        /// (Shield Hero tanks, Crimson Demon casts, Goblin Slayer shoots),
        /// scaled to their Guild rank. Falls back to Generalist for any slot
        /// without a mapped archetype.
        /// </summary>
        public static void ApplyPersonaSkills(Pawn pawn, GuildRank rank, GuildIdentity identity)
        {
            if (pawn == null) return;
            try
            {
                GuildSkillProfiles.ApplySkills(
                    pawn, rank, GuildSkillProfiles.ArchetypeFor(identity));
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} ApplyPersonaSkills failed for {pawn.LabelShortCap}: {ex.Message}");
            }
        }

        private static ThingDef FirstAvailable(params string[] defNames)
        {
            for (int i = 0; i < defNames.Length; i++)
            {
                var d = DefDatabase<ThingDef>.GetNamedSilentFail(defNames[i]);
                if (d != null) return d;
            }
            return null;
        }

        private static ThingDef FirstAvailableApparel(params string[] defNames)
        {
            for (int i = 0; i < defNames.Length; i++)
            {
                var d = DefDatabase<ThingDef>.GetNamedSilentFail(defNames[i]);
                if (d != null && d.IsApparel) return d;
            }
            return null;
        }

        private static QualityCategory QualityForRank(GuildRank rank)
        {
            switch (rank)
            {
                case GuildRank.SSS: return QualityCategory.Legendary;
                case GuildRank.SS:  return QualityCategory.Masterwork;
                case GuildRank.S:   return QualityCategory.Excellent;
                case GuildRank.A:
                case GuildRank.B:   return QualityCategory.Good;
                case GuildRank.C:
                case GuildRank.D:   return QualityCategory.Normal;
                default:            return QualityCategory.Poor;
            }
        }

        private static void EquipApparel(Pawn pawn, ThingDef def, ThingDef stuff, QualityCategory quality, bool recolor)
        {
            ThingDef chosenStuff = def.MadeFromStuff ? stuff : null;
            var apparel = (Apparel)ThingMaker.MakeThing(def, chosenStuff);
            apparel.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Outsider);

            if (recolor)
            {
                var col = apparel.TryGetComp<CompColorable>();
                if (col != null) col.SetColor(GuildGrey);
                else apparel.DrawColor = GuildGrey;
            }

            pawn.apparel.Wear(apparel, dropReplacedApparel: false, locked: false);
        }

        /// <summary>
        /// Strip any auto-assigned faction ideology so Guild members do not inherit
        /// a random custom doctrine. Safe to call when Ideology DLC is inactive.
        /// </summary>
        private static void ClearIdeology(Pawn pawn)
        {
            if (!ModsConfig.IdeologyActive) return;
            if (pawn?.ideo == null) return;

            try
            {
                pawn.ideo.SetIdeo(null);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Failed to clear ideology on {pawn.LabelShortCap}: {ex.Message}");
            }
        }

        /// <summary>
        /// Strip the faction-level ideo reference so IdeoManager doesn't find a
        /// mismatch between the removed ideo and the faction that still points to it.
        /// Must run after all pawn ideos are cleared. Safe to call repeatedly.
        /// </summary>
        public static void ClearFactionIdeology(Faction faction)
        {
            if (!ModsConfig.IdeologyActive) return;
            if (faction?.ideos == null) return;

            try
            {
                var primary = faction.ideos.PrimaryIdeo;
                if (primary == null) return;

                Traverse.Create(faction.ideos).Field("primaryIdeo").SetValue(null);

                var minorField = Traverse.Create(faction.ideos).Field("minorIdeos");
                if (minorField.GetValue() is System.Collections.IList minorList)
                    minorList.Clear();
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Failed to clear faction ideology: {ex.Message}");
            }
        }

        /// <summary>
        /// Reassert a pawn's rank trait and level to the target rank. Call this AFTER
        /// all other generation steps so nothing downstream can downgrade the pawn.
        /// Also used by save migration to heal roster members that drifted off-rank.
        ///
        /// Behavior:
        ///  - If stats were never initialized: generate fresh, derive level.
        ///  - If saved stats imply a level outside the rank's band (broken save from
        ///    older buggy generation, or stats locked in before the rank was forced):
        ///    regenerate stats and re-derive level so rank/level/stats agree.
        ///  - Otherwise: keep the saved stats and only realign currentLevel with them.
        /// </summary>
        public static void ReassertRank(Pawn pawn, GuildRank rank, bool isLeo = false, bool isGuildMaster = false)
        {
            if (pawn == null) return;
            try
            {
                string suffix = rank.ToRankSuffix();
                PawnStatGenerator.AssignRankTrait(pawn, suffix);

                var comp = IsekaiComponent.GetCached(pawn);
                if (comp == null) return;

                var band = rank.GetLevelBand();
                int[] favored = BiasForSlot(isLeo, isGuildMaster);

                // Compute the level implied by the currently-stored stat allocation.
                int statImpliedLevel;
                try { statImpliedLevel = PawnStatGenerator.CalculateLevelFromStats(comp.stats); }
                catch { statImpliedLevel = -1; }

                bool needsRegen =
                    !comp.statsInitialized ||
                    statImpliedLevel < band.min ||
                    statImpliedLevel > band.max;

                if (needsRegen)
                {
                    // Arthur regenerates at his authored level, never a roll, and
                    // both canonical roles keep their favored-stat weighting.
                    int targetLevel = isLeo
                        ? UnityEngine.Mathf.Clamp(ArthurLevel, band.min, band.max)
                        : Rand.RangeInclusive(band.min, band.max);
                    DistributeStatsForLevel(comp.stats, targetLevel, favored);

                    comp.currentLevel = targetLevel;
                    comp.currentXP = 0;
                    comp.statsInitialized = true;
                    comp.traitsRolled = true;
                    return;
                }

                // Stats already match the rank band: keep them, just realign level.
                // Arthur stays pinned so CalculateLevelFromStats rounding can't
                // drift him off his authored level over repeated loads.
                comp.currentLevel = isLeo
                    ? UnityEngine.Mathf.Clamp(ArthurLevel, band.min, band.max)
                    : statImpliedLevel;
                comp.traitsRolled = true;
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} ReassertRank({rank}) failed for {pawn?.LabelShortCap}: {ex.Message}");
            }
        }
    }
}
