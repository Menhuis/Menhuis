using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using IsekaiLeveling.SkillTree;

namespace IsekaiLeveling.CharacterForge
{
    /// <summary>
    /// The Character Forge: build, edit, capture and protect fully authored characters.
    ///
    /// WHY THIS EXISTS. This mod has five separate systems that rewrite a pawn's stats
    /// after the fact: raid ranking (hooked on every assault lord), role redistribution,
    /// second-chance stat generation, constellation auto-assignment and the VPE psycast
    /// roll. Every authored-pawn feature so far has survived them by adding its own
    /// hardcoded exemption to each one (the bounty pawns' IsBountyPawn check), and every
    /// new feature re-discovers the problem: the title duel rival shipped with carefully
    /// mirrored stats and arrived level 7 rank F, because the raid ranker saw his assault
    /// lord and re-rolled him against an empty map.
    ///
    /// The forge replaces the whack-a-mole with one contract:
    ///
    ///   A pawn built or edited here is LOCKED (comp.forgeLocked, scribed), and every
    ///   automatic mutator checks IsLocked and stands down. Locked means "authored":
    ///   generators keep their hands off. It does NOT freeze the character; XP, levelling
    ///   and the player's own choices still work, because those are play, not generation.
    ///
    /// API SURFACE, all defName/string keyed so addons need no compile-time types:
    ///   Generate(spec)            new pawn from a spec (kind + faction + everything else)
    ///   Generate("DefName")       same, from an IsekaiCharacterDef shipped in XML
    ///   Apply(pawn, spec)         overlay a spec onto a LIVE pawn (the dev panel path)
    ///   Capture(pawn)             read a live pawn back into a spec
    ///   ExportXml(spec, name)     emit the spec as a ready-to-paste IsekaiCharacterDef
    ///   IsLocked / SetLocked      the protection contract
    ///
    /// Every Apply section is individually fault-isolated and warns with the section name
    /// and pawn, so a bad def name in an addon's spec costs that one section, not the
    /// character, and the author is told exactly what failed to resolve.
    /// </summary>
    public static class IsekaiCharacterForge
    {
        // ── The lock ────────────────────────────────────────────────────────────

        /// <summary>True when this pawn is authored and automatic mutators must not touch it.</summary>
        public static bool IsLocked(Pawn pawn)
        {
            if (pawn == null) return false;
            var comp = IsekaiComponent.GetCached(pawn);
            return comp != null && comp.forgeLocked;
        }

        public static void SetLocked(Pawn pawn, bool locked)
        {
            var comp = pawn != null ? IsekaiComponent.GetCached(pawn) : null;
            if (comp != null) comp.forgeLocked = locked;
        }

        // ── Generate ────────────────────────────────────────────────────────────

        /// <summary>Generate a new pawn from an IsekaiCharacterDef by name. Null if the def is missing.</summary>
        public static Pawn Generate(string characterDefName, int tile = -1, bool locked = true)
        {
            var def = DefDatabase<IsekaiCharacterDef>.GetNamedSilentFail(characterDefName);
            if (def?.spec == null)
            {
                Log.Warning($"[Isekai Forge] No IsekaiCharacterDef named '{characterDefName}'.");
                return null;
            }
            return Generate(def.spec, tile, locked);
        }

        /// <summary>
        /// Generate a new pawn and author it. Generation postfixes (random stats, role
        /// shaping) run first and are then overwritten by the spec, which is why Apply
        /// comes after GeneratePawn rather than fighting it during.
        /// </summary>
        public static Pawn Generate(IsekaiCharacterSpec spec, int tile = -1, bool locked = true)
        {
            if (spec == null) return null;
            try
            {
                PawnKindDef kind = ResolveDef<PawnKindDef>(spec.pawnKind, "pawnKind")
                    ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Elite")
                    ?? PawnKindDefOf.Pirate;

                Faction faction = ResolveFaction(spec.faction);

                var req = new PawnGenerationRequest(
                    kind, faction, PawnGenerationContext.NonPlayer,
                    tile >= 0 ? tile : -1,
                    forceGenerateNewPawn: true, allowDowned: false, allowDead: false);
                req.RelationWithExtraPawnChanceFactor = 0f;
                req.ColonistRelationChanceFactor = 0f;
                if (spec.gender == "Male") req.FixedGender = Gender.Male;
                else if (spec.gender == "Female") req.FixedGender = Gender.Female;
                if (spec.biologicalAgeYears.HasValue) req.FixedBiologicalAge = spec.biologicalAgeYears;
                if (spec.chronologicalAgeYears.HasValue) req.FixedChronologicalAge = spec.chronologicalAgeYears;

                Pawn pawn = PawnGenerator.GeneratePawn(req);
                if (pawn == null) return null;

                Apply(pawn, spec, locked);
                return pawn;
            }
            catch (Exception ex)
            {
                Log.Error($"[Isekai Forge] Generate failed: {ex}");
                return null;
            }
        }

        // ── Apply ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Overlay a spec onto a live (or freshly generated) pawn. Null fields leave the
        /// pawn as it is, so this is safe for partial edits from the dev panel.
        /// </summary>
        public static void Apply(Pawn pawn, IsekaiCharacterSpec spec, bool thenLock = true)
        {
            if (pawn == null || spec == null) return;

            Section(pawn, "identity",    () => ApplyIdentity(pawn, spec));
            Section(pawn, "backstory",   () => ApplyBackstory(pawn, spec));
            Section(pawn, "appearance",  () => ApplyAppearance(pawn, spec));
            Section(pawn, "traits",      () => ApplyTraits(pawn, spec));
            Section(pawn, "skills",      () => ApplySkills(pawn, spec));
            Section(pawn, "isekai",      () => ApplyIsekai(pawn, spec));
            Section(pawn, "gear",        () => ApplyGear(pawn, spec));
            Section(pawn, "inventory",   () => ApplyInventory(pawn, spec));

            if (thenLock) SetLocked(pawn, true);

            // One redraw at the end rather than per section.
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            PortraitsCache.SetDirty(pawn);
        }

        private static void Section(Pawn pawn, string name, Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Forge] Section '{name}' failed for {pawn?.LabelShortCap}: {ex.Message}");
            }
        }

        private static void ApplyIdentity(Pawn pawn, IsekaiCharacterSpec spec)
        {
            if (spec.firstName != null || spec.nickName != null || spec.lastName != null)
            {
                var current = pawn.Name as NameTriple;
                string first = spec.firstName ?? current?.First ?? pawn.LabelShort;
                string last = spec.lastName ?? current?.Last ?? "";
                string nick = spec.nickName ?? current?.Nick ?? first;
                pawn.Name = new NameTriple(first, nick, last);
            }

            if (spec.biologicalAgeYears.HasValue && pawn.ageTracker != null)
                pawn.ageTracker.AgeBiologicalTicks = (long)(spec.biologicalAgeYears.Value * 3600000L);
            if (spec.chronologicalAgeYears.HasValue && pawn.ageTracker != null)
                pawn.ageTracker.AgeChronologicalTicks = (long)(spec.chronologicalAgeYears.Value * 3600000L);
        }

        private static void ApplyBackstory(Pawn pawn, IsekaiCharacterSpec spec)
        {
            if (pawn.story == null) return;
            var child = ResolveDef<BackstoryDef>(spec.childhood, "childhood");
            var adult = ResolveDef<BackstoryDef>(spec.adulthood, "adulthood");
            if (child != null) pawn.story.Childhood = child;
            if (adult != null) pawn.story.Adulthood = adult;
        }

        private static void ApplyAppearance(Pawn pawn, IsekaiCharacterSpec spec)
        {
            if (pawn.story != null)
            {
                var hair = ResolveDef<HairDef>(spec.hairDef, "hairDef");
                if (hair != null) pawn.story.hairDef = hair;
                if (spec.hairColor.HasValue) pawn.story.HairColor = spec.hairColor.Value;

                var body = ResolveDef<BodyTypeDef>(spec.bodyType, "bodyType");
                if (body != null) pawn.story.bodyType = body;
                var head = ResolveDef<HeadTypeDef>(spec.headType, "headType");
                if (head != null) pawn.story.headType = head;

                if (spec.skinColorOverride.HasValue)
                    pawn.story.skinColorOverride = spec.skinColorOverride.Value;
            }

            if (pawn.style != null)
            {
                var beard = ResolveDef<BeardDef>(spec.beardDef, "beardDef");
                if (beard != null) pawn.style.beardDef = beard;
                var face = ResolveDef<TattooDef>(spec.faceTattoo, "faceTattoo");
                if (face != null) pawn.style.FaceTattoo = face;
                var bodyTat = ResolveDef<TattooDef>(spec.bodyTattoo, "bodyTattoo");
                if (bodyTat != null) pawn.style.BodyTattoo = bodyTat;
            }
        }

        private static void ApplyTraits(Pawn pawn, IsekaiCharacterSpec spec)
        {
            var traits = pawn.story?.traits;
            if (traits == null) return;

            if (spec.clearExistingTraits)
            {
                // Rank and title traits are the mod's own bookkeeping, re-derived from the
                // pawn's numbers; clearing them here would just desync them until the next
                // refresh put them back.
                foreach (var t in traits.allTraits.ToList())
                {
                    string dn = t?.def?.defName;
                    if (dn == null) continue;
                    if (dn.StartsWith("Isekai_Rank_") || dn.StartsWith(Patches.TraitColorPatch.TitleTraitPrefix))
                        continue;
                    traits.RemoveTrait(t);
                }
            }

            if (spec.traits == null) return;
            foreach (var ts in spec.traits)
            {
                var def = ResolveDef<TraitDef>(ts?.def, "trait");
                if (def == null) continue;
                if (traits.HasTrait(def)) continue;
                traits.GainTrait(new Trait(def, ts.degree, forced: true));
            }
        }

        private static void ApplySkills(Pawn pawn, IsekaiCharacterSpec spec)
        {
            if (spec.skills == null || pawn.skills == null) return;
            foreach (var ss in spec.skills)
            {
                var def = ResolveDef<SkillDef>(ss?.def, "skill");
                if (def == null) continue;
                var record = pawn.skills.GetSkill(def);
                if (record == null) continue;
                record.Level = Mathf.Clamp(ss.level, 0, 20);
                record.passion = ss.passion >= 2 ? Passion.Major
                               : ss.passion == 1 ? Passion.Minor
                               : Passion.None;
                record.xpSinceLastLevel = 0f;
            }
        }

        /// <summary>
        /// The Isekai layer. The one consistency rule: RANK IS NEVER SET, it always follows
        /// the final level, and when the spec gives stats without a level the level is
        /// derived from the allocation exactly the way every organic pawn's is. A spec can
        /// therefore never produce the level-7-rank-F mismatch this system was built to end.
        /// </summary>
        private static void ApplyIsekai(Pawn pawn, IsekaiCharacterSpec spec)
        {
            var comp = pawn.GetComp<IsekaiComponent>();
            if (comp == null) return;
            if (comp.stats == null) comp.stats = new IsekaiStatAllocation();

            bool statsTouched = false;
            void Set(int? v, ref int field) { if (v.HasValue) { field = Mathf.Max(0, v.Value); statsTouched = true; } }
            Set(spec.strength, ref comp.stats.strength);
            Set(spec.dexterity, ref comp.stats.dexterity);
            Set(spec.vitality, ref comp.stats.vitality);
            Set(spec.intelligence, ref comp.stats.intelligence);
            Set(spec.wisdom, ref comp.stats.wisdom);
            Set(spec.charisma, ref comp.stats.charisma);

            if (spec.availableStatPoints.HasValue)
                comp.stats.availableStatPoints = Mathf.Max(0, spec.availableStatPoints.Value);

            if (spec.level.HasValue)
                comp.currentLevel = Mathf.Clamp(spec.level.Value, 1, IsekaiMod.Settings?.MaxLevel ?? 1600);
            else if (statsTouched)
                comp.currentLevel = PawnStatGenerator.CalculateLevelFromStats(comp.stats);

            if (spec.xp.HasValue) comp.currentXP = Mathf.Max(0, spec.xp.Value);

            // An authored level may be lower than the one the pawn had: without this the
            // resurrection cache would put the old one back at the next spawn.
            Patches.ResurrectionPreserver.Forget(pawn);

            if (statsTouched || spec.level.HasValue)
            {
                comp.statsInitialized = true;
                comp.traitsRolled = true;
                comp.InvalidateStatCache();
                PawnStatGenerator.AssignRankTrait(pawn, MobRanking.MobRankUtility.RankStringFromLevel(comp.currentLevel));
            }

            // Constellation. An exact node list (a build preset) takes precedence over the
            // auto-spender: the nodes are written verbatim and the runtime set rebuilt, so
            // a captured build round-trips node for node instead of being re-derived.
            if (spec.constellationNodes != null && comp.passiveTree != null)
            {
                if (string.IsNullOrEmpty(spec.constellation))
                {
                    Log.Warning($"[Isekai Forge] constellationNodes given without a constellation tree for {pawn.LabelShortCap} — preset skipped.");
                }
                else
                {
                    comp.passiveTree.FullRespec();
                    comp.passiveTree.assignedTree = spec.constellation;
                    comp.passiveTree.unlockedNodeIds.Clear();
                    comp.passiveTree.unlockedNodeIds.AddRange(spec.constellationNodes.Distinct());
                    comp.passiveTree.RebuildUnlockedSet();
                    comp.passiveTree.availablePoints = Mathf.Max(0, spec.constellationPoints ?? 0);
                }
            }
            else if (spec.constellation != null && comp.passiveTree != null)
            {
                comp.passiveTree.FullRespec();
                if (spec.constellation.Length > 0)
                {
                    var tree = TreeAutoAssigner.FindTree(spec.constellation);
                    if (tree == null)
                    {
                        Log.Warning($"[Isekai Forge] Unknown constellation '{spec.constellation}' for {pawn.LabelShortCap}.");
                    }
                    else
                    {
                        int points = spec.constellationPoints ?? Mathf.Max(0, comp.currentLevel / 5);
                        comp.passiveTree.assignedTree = spec.constellation;

                        var secondary = spec.constellationSecondary != null
                            ? TreeAutoAssigner.FindTree(spec.constellationSecondary) : null;
                        int secondaryShare = secondary != null ? Mathf.RoundToInt(points * 0.4f) : 0;

                        TreeAutoAssigner.SpendPointsOnTree(comp.passiveTree, tree, points - secondaryShare);
                        if (secondary != null)
                            TreeAutoAssigner.SpendPointsOnTree(comp.passiveTree, secondary, secondaryShare);
                    }
                }
            }

            if (!spec.skipTitleRefresh)
                IsekaiTitleApplier.Refresh(pawn, comp);

            if (spec.rollPsycastBonus)
                Compatibility.VPEPsycastRankBonus.TryApplyForced(pawn, comp);
        }

        private static void ApplyGear(Pawn pawn, IsekaiCharacterSpec spec)
        {
            if (spec.weapon != null && pawn.equipment != null)
            {
                var weapon = MakeGear(spec.weapon, "weapon") as ThingWithComps;
                if (weapon != null)
                {
                    pawn.equipment.DestroyAllEquipment();
                    pawn.equipment.AddEquipment(weapon);
                    // Keep Simple Sidearms' weapon memory pointing at the authored primary.
                    Compatibility.SimpleSidearmsCompatibility.InformAddedPrimary(pawn, weapon);
                }
            }

            if (pawn.apparel != null)
            {
                if (spec.clearExistingApparel)
                    pawn.apparel.DestroyAll();

                if (spec.apparel != null)
                {
                    foreach (var gs in spec.apparel)
                    {
                        if (MakeGear(gs, "apparel") is Apparel item)
                        {
                            if (ApparelUtility.HasPartsToWear(pawn, item.def))
                                pawn.apparel.Wear(item, dropReplacedApparel: false);
                            else item.Destroy();
                        }
                    }
                }
            }
        }

        private static void ApplyInventory(Pawn pawn, IsekaiCharacterSpec spec)
        {
            var inv = pawn.inventory?.innerContainer;
            if (inv == null) return;

            if (spec.inventorySilver.HasValue)
            {
                // Replace rather than stack, so re-applying a spec is idempotent.
                foreach (var sil in inv.Where(t => t?.def == ThingDefOf.Silver).ToList())
                { inv.Remove(sil); sil.Destroy(); }

                int remaining = spec.inventorySilver.Value;
                while (remaining > 0)
                {
                    Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                    silver.stackCount = Mathf.Min(remaining, silver.def.stackLimit);
                    remaining -= silver.stackCount;
                    inv.TryAdd(silver);
                }
            }

            if (spec.inventoryItems != null)
            {
                foreach (var gs in spec.inventoryItems)
                {
                    var thing = MakeGear(gs, "inventory");
                    if (thing == null) continue;
                    thing.stackCount = Mathf.Max(1, gs.count);
                    inv.TryAdd(thing);
                }
            }
        }

        // ── Capture ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Read a live pawn back into a spec: dress a pawn up in play, capture it, export
        /// it, ship it in an addon. Rank and title traits are skipped (system-managed) and
        /// the constellation captures the assigned tree at the pawn's natural point rate.
        /// </summary>
        public static IsekaiCharacterSpec Capture(Pawn pawn)
        {
            if (pawn == null) return null;
            var spec = new IsekaiCharacterSpec();

            spec.pawnKind = pawn.kindDef?.defName;
            spec.faction = pawn.Faction?.def?.defName;

            if (pawn.Name is NameTriple name)
            { spec.firstName = name.First; spec.nickName = name.Nick; spec.lastName = name.Last; }
            spec.gender = pawn.gender.ToString();
            if (pawn.ageTracker != null)
            {
                spec.biologicalAgeYears = pawn.ageTracker.AgeBiologicalYearsFloat;
                spec.chronologicalAgeYears = pawn.ageTracker.AgeChronologicalYearsFloat;
            }

            spec.childhood = pawn.story?.Childhood?.defName;
            spec.adulthood = pawn.story?.Adulthood?.defName;

            spec.hairDef = pawn.story?.hairDef?.defName;
            spec.hairColor = pawn.story?.HairColor;
            spec.beardDef = pawn.style?.beardDef?.defName;
            spec.bodyType = pawn.story?.bodyType?.defName;
            spec.headType = pawn.story?.headType?.defName;
            spec.faceTattoo = pawn.style?.FaceTattoo?.defName;
            spec.bodyTattoo = pawn.style?.BodyTattoo?.defName;
            if (pawn.story?.skinColorOverride != null)
                spec.skinColorOverride = pawn.story.skinColorOverride;

            var traits = pawn.story?.traits?.allTraits;
            if (traits != null)
            {
                spec.traits = new List<TraitSpec>();
                foreach (var t in traits)
                {
                    string dn = t?.def?.defName;
                    if (dn == null) continue;
                    if (dn.StartsWith("Isekai_Rank_") || dn.StartsWith(Patches.TraitColorPatch.TitleTraitPrefix))
                        continue;
                    spec.traits.Add(new TraitSpec { def = dn, degree = t.Degree });
                }
            }

            if (pawn.skills != null)
            {
                spec.skills = pawn.skills.skills
                    .Select(s => new SkillSpec
                    {
                        def = s.def.defName,
                        level = s.Level,
                        passion = s.passion == Passion.Major ? 2 : s.passion == Passion.Minor ? 1 : 0
                    }).ToList();
            }

            var comp = IsekaiComponent.GetCached(pawn);
            if (comp?.stats != null)
            {
                spec.strength = comp.stats.strength;
                spec.dexterity = comp.stats.dexterity;
                spec.vitality = comp.stats.vitality;
                spec.intelligence = comp.stats.intelligence;
                spec.wisdom = comp.stats.wisdom;
                spec.charisma = comp.stats.charisma;
                spec.level = comp.currentLevel;
                spec.xp = comp.currentXP;
                spec.constellation = comp.passiveTree?.assignedTree ?? "";
                var nodes = comp.passiveTree?.unlockedNodeIds;
                if (nodes != null && nodes.Count > 0)
                    spec.constellationNodes = new List<string>(nodes);
            }

            var weapon = pawn.equipment?.Primary;
            if (weapon != null)
                spec.weapon = CaptureGear(weapon);

            var worn = pawn.apparel?.WornApparel;
            if (worn != null && worn.Count > 0)
                spec.apparel = worn.Select(CaptureGear).ToList();

            return spec;
        }

        private static GearSpec CaptureGear(Thing thing)
        {
            var gs = new GearSpec { def = thing.def.defName, stuff = thing.Stuff?.defName, count = thing.stackCount };
            if (thing.TryGetQuality(out QualityCategory q)) gs.quality = q.ToString();
            return gs;
        }

        // ── Export ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Emit a spec as a ready-to-paste IsekaiCharacterDef. Written by hand rather than
        /// through a serializer so the output is exactly the XML an addon author would
        /// write, in the field order the spec documents, with nulls simply absent.
        /// </summary>
        public static string ExportXml(IsekaiCharacterSpec s, string defName)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"<IsekaiLeveling.CharacterForge.IsekaiCharacterDef>");
            sb.AppendLine($"    <defName>{defName}</defName>");
            sb.AppendLine($"    <label>{(s.nickName ?? s.firstName ?? defName).ToLowerInvariant()}</label>");
            sb.AppendLine($"    <spec>");

            void Tag(string tag, object v)
            {
                if (v == null) return;
                if (v is Color c) sb.AppendLine($"        <{tag}>({c.r:0.###}, {c.g:0.###}, {c.b:0.###})</{tag}>");
                else if (v is float f) sb.AppendLine($"        <{tag}>{f:0.##}</{tag}>");
                else sb.AppendLine($"        <{tag}>{v}</{tag}>");
            }

            Tag("pawnKind", s.pawnKind); Tag("faction", s.faction);
            Tag("firstName", s.firstName); Tag("nickName", s.nickName); Tag("lastName", s.lastName);
            Tag("gender", s.gender);
            Tag("biologicalAgeYears", s.biologicalAgeYears); Tag("chronologicalAgeYears", s.chronologicalAgeYears);
            Tag("childhood", s.childhood); Tag("adulthood", s.adulthood);
            Tag("hairDef", s.hairDef); Tag("hairColor", s.hairColor); Tag("beardDef", s.beardDef);
            Tag("bodyType", s.bodyType); Tag("headType", s.headType);
            Tag("faceTattoo", s.faceTattoo); Tag("bodyTattoo", s.bodyTattoo);
            Tag("skinColorOverride", s.skinColorOverride);

            if (s.traits != null && s.traits.Count > 0)
            {
                sb.AppendLine("        <traits>");
                foreach (var t in s.traits)
                    sb.AppendLine($"            <li><def>{t.def}</def><degree>{t.degree}</degree></li>");
                sb.AppendLine("        </traits>");
            }
            if (s.skills != null && s.skills.Count > 0)
            {
                sb.AppendLine("        <skills>");
                foreach (var sk in s.skills)
                    sb.AppendLine($"            <li><def>{sk.def}</def><level>{sk.level}</level><passion>{sk.passion}</passion></li>");
                sb.AppendLine("        </skills>");
            }

            Tag("strength", s.strength); Tag("dexterity", s.dexterity); Tag("vitality", s.vitality);
            Tag("intelligence", s.intelligence); Tag("wisdom", s.wisdom); Tag("charisma", s.charisma);
            Tag("level", s.level); Tag("xp", s.xp);
            if (!string.IsNullOrEmpty(s.constellation)) Tag("constellation", s.constellation);
            Tag("constellationSecondary", s.constellationSecondary);
            if (s.constellationNodes != null && s.constellationNodes.Count > 0)
            {
                sb.AppendLine("        <constellationNodes>");
                foreach (string node in s.constellationNodes)
                    sb.AppendLine($"            <li>{node}</li>");
                sb.AppendLine("        </constellationNodes>");
            }
            if (s.rollPsycastBonus) Tag("rollPsycastBonus", "true");

            void Gear(string tag, GearSpec g)
            {
                if (g == null) return;
                sb.Append($"        <{tag}><def>{g.def}</def>");
                if (g.stuff != null) sb.Append($"<stuff>{g.stuff}</stuff>");
                if (g.quality != null) sb.Append($"<quality>{g.quality}</quality>");
                if (g.count != 1) sb.Append($"<count>{g.count}</count>");
                sb.AppendLine($"</{tag}>");
            }
            Gear("weapon", s.weapon);
            if (s.apparel != null && s.apparel.Count > 0)
            {
                sb.AppendLine("        <apparel>");
                foreach (var a in s.apparel)
                {
                    sb.Append("            <li><def>").Append(a.def).Append("</def>");
                    if (a.stuff != null) sb.Append($"<stuff>{a.stuff}</stuff>");
                    if (a.quality != null) sb.Append($"<quality>{a.quality}</quality>");
                    sb.AppendLine("</li>");
                }
                sb.AppendLine("        </apparel>");
            }
            Tag("inventorySilver", s.inventorySilver);

            sb.AppendLine("    </spec>");
            sb.AppendLine("</IsekaiLeveling.CharacterForge.IsekaiCharacterDef>");
            return sb.ToString();
        }

        // ── Import ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Parse a spec out of XML text: a full IsekaiCharacterDef, a bare &lt;spec&gt;
        /// block, or a whole &lt;Defs&gt; file containing one. The inverse of
        /// <see cref="ExportXml"/>, so a build exported on one save (or shared as text)
        /// round-trips into another. Returns null with a warning when nothing parseable
        /// is found; unknown tags are ignored rather than fatal so presets survive schema
        /// growth in either direction.
        ///
        /// NO CALLER IN THE MOD RIGHT NOW. The forge panel's Import and Export buttons
        /// were taken out: the panel earns its keep as a live editor, and build presets
        /// as a shipped feature are a separate decision still to be made. This half of
        /// the pair is kept rather than deleted so that decision does not start by
        /// rewriting a working parser. ExportXml still runs from the capture-pawn dev
        /// action, so the two halves are no longer symmetric.
        /// </summary>
        public static IsekaiCharacterSpec ParseSpecXml(string xml)
        {
            if (string.IsNullOrEmpty(xml)) return null;
            try
            {
                var doc = new System.Xml.XmlDocument();
                doc.LoadXml(xml.Trim());

                System.Xml.XmlNode specNode = doc.DocumentElement?.Name == "spec"
                    ? doc.DocumentElement
                    : doc.SelectSingleNode("//spec");
                if (specNode == null)
                {
                    Log.Warning("[Isekai Forge] Import: no <spec> element found in the XML.");
                    return null;
                }

                var s = new IsekaiCharacterSpec();
                foreach (System.Xml.XmlNode n in specNode.ChildNodes)
                {
                    if (n.NodeType != System.Xml.XmlNodeType.Element) continue;
                    string v = n.InnerText?.Trim();
                    switch (n.Name)
                    {
                        case "pawnKind": s.pawnKind = v; break;
                        case "faction": s.faction = v; break;
                        case "firstName": s.firstName = v; break;
                        case "nickName": s.nickName = v; break;
                        case "lastName": s.lastName = v; break;
                        case "gender": s.gender = v; break;
                        case "biologicalAgeYears": s.biologicalAgeYears = ParseF(v); break;
                        case "chronologicalAgeYears": s.chronologicalAgeYears = ParseF(v); break;
                        case "childhood": s.childhood = v; break;
                        case "adulthood": s.adulthood = v; break;
                        case "hairDef": s.hairDef = v; break;
                        case "hairColor": s.hairColor = ParseColor(v); break;
                        case "beardDef": s.beardDef = v; break;
                        case "bodyType": s.bodyType = v; break;
                        case "headType": s.headType = v; break;
                        case "faceTattoo": s.faceTattoo = v; break;
                        case "bodyTattoo": s.bodyTattoo = v; break;
                        case "skinColorOverride": s.skinColorOverride = ParseColor(v); break;
                        case "clearExistingTraits": s.clearExistingTraits = v == "true" || v == "True"; break;
                        case "clearExistingApparel": s.clearExistingApparel = v == "true" || v == "True"; break;
                        case "skipTitleRefresh": s.skipTitleRefresh = v == "true" || v == "True"; break;
                        case "rollPsycastBonus": s.rollPsycastBonus = v == "true" || v == "True"; break;
                        case "strength": s.strength = ParseI(v); break;
                        case "dexterity": s.dexterity = ParseI(v); break;
                        case "vitality": s.vitality = ParseI(v); break;
                        case "intelligence": s.intelligence = ParseI(v); break;
                        case "wisdom": s.wisdom = ParseI(v); break;
                        case "charisma": s.charisma = ParseI(v); break;
                        case "level": s.level = ParseI(v); break;
                        case "xp": s.xp = ParseI(v); break;
                        case "availableStatPoints": s.availableStatPoints = ParseI(v); break;
                        case "constellation": s.constellation = v; break;
                        case "constellationSecondary": s.constellationSecondary = v; break;
                        case "constellationPoints": s.constellationPoints = ParseI(v); break;
                        case "inventorySilver": s.inventorySilver = ParseI(v); break;
                        case "constellationNodes":
                            s.constellationNodes = ChildTexts(n);
                            break;
                        case "traits":
                            s.traits = new List<TraitSpec>();
                            foreach (System.Xml.XmlNode li in n.ChildNodes)
                                if (li.Name == "li")
                                    s.traits.Add(new TraitSpec
                                    {
                                        def = Child(li, "def"),
                                        degree = ParseI(Child(li, "degree")) ?? 0
                                    });
                            break;
                        case "skills":
                            s.skills = new List<SkillSpec>();
                            foreach (System.Xml.XmlNode li in n.ChildNodes)
                                if (li.Name == "li")
                                    s.skills.Add(new SkillSpec
                                    {
                                        def = Child(li, "def"),
                                        level = ParseI(Child(li, "level")) ?? 0,
                                        passion = ParseI(Child(li, "passion")) ?? 0
                                    });
                            break;
                        case "weapon": s.weapon = ParseGear(n); break;
                        case "apparel":
                            s.apparel = new List<GearSpec>();
                            foreach (System.Xml.XmlNode li in n.ChildNodes)
                                if (li.Name == "li") s.apparel.Add(ParseGear(li));
                            break;
                        case "inventoryItems":
                            s.inventoryItems = new List<GearSpec>();
                            foreach (System.Xml.XmlNode li in n.ChildNodes)
                                if (li.Name == "li") s.inventoryItems.Add(ParseGear(li));
                            break;
                    }
                }
                return s;
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Forge] Import failed: {ex.Message}");
                return null;
            }
        }

        private static int? ParseI(string v) => int.TryParse(v, out int i) ? (int?)i : null;
        private static float? ParseF(string v) =>
            float.TryParse(v, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float f) ? (float?)f : null;

        private static Color? ParseColor(string v)
        {
            try
            {
                var parts = v.Trim('(', ')').Split(',');
                if (parts.Length < 3) return null;
                return new Color(
                    float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
                    float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture),
                    float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture));
            }
            catch { return null; }
        }

        private static string Child(System.Xml.XmlNode node, string name)
        {
            foreach (System.Xml.XmlNode c in node.ChildNodes)
                if (c.Name == name) return c.InnerText?.Trim();
            return null;
        }

        private static List<string> ChildTexts(System.Xml.XmlNode node)
        {
            var list = new List<string>();
            foreach (System.Xml.XmlNode c in node.ChildNodes)
                if (c.Name == "li" && !string.IsNullOrEmpty(c.InnerText))
                    list.Add(c.InnerText.Trim());
            return list.Count > 0 ? list : null;
        }

        private static GearSpec ParseGear(System.Xml.XmlNode node)
        {
            return new GearSpec
            {
                def = Child(node, "def"),
                stuff = Child(node, "stuff"),
                quality = Child(node, "quality"),
                count = ParseI(Child(node, "count")) ?? 1
            };
        }

        // ── Resolution helpers ──────────────────────────────────────────────────

        private static T ResolveDef<T>(string defName, string fieldLabel) where T : Def
        {
            if (string.IsNullOrEmpty(defName)) return null;
            var def = DefDatabase<T>.GetNamedSilentFail(defName);
            if (def == null)
                Log.Warning($"[Isekai Forge] Unknown {fieldLabel} def '{defName}' — field skipped.");
            return def;
        }

        private static Faction ResolveFaction(string factionDefName)
        {
            if (factionDefName == "player") return Faction.OfPlayer;
            if (!string.IsNullOrEmpty(factionDefName))
            {
                var fdef = DefDatabase<FactionDef>.GetNamedSilentFail(factionDefName);
                var found = fdef != null ? Find.FactionManager.FirstFactionOfDef(fdef) : null;
                if (found != null) return found;
                Log.Warning($"[Isekai Forge] Faction '{factionDefName}' not found in this world — using a hostile faction.");
            }
            return Quests.IncidentWorker_IsekaiHunt.GetHostileFactionForBounty();
        }

        private static Thing MakeGear(GearSpec gs, string fieldLabel)
        {
            var def = ResolveDef<ThingDef>(gs?.def, fieldLabel);
            if (def == null) return null;
            ThingDef stuff = null;
            if (gs.stuff != null) stuff = ResolveDef<ThingDef>(gs.stuff, fieldLabel + ".stuff");
            if (stuff == null && def.MadeFromStuff) stuff = GenStuff.DefaultStuffFor(def);

            var thing = ThingMaker.MakeThing(def, stuff);
            if (gs.quality != null && System.Enum.TryParse(gs.quality, true, out QualityCategory q))
                thing.TryGetComp<CompQuality>()?.SetQuality(q, ArtGenerationContext.Outsider);
            return thing;
        }
    }
}
