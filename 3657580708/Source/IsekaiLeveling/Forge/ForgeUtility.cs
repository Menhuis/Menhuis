using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.Forge
{
    /// <summary>
    /// Static utility methods for forge system calculations:
    /// refinement costs, success/failure rates, and stat bonus formulas.
    /// </summary>
    public static class ForgeUtility
    {
        // ── Refinement cost item defNames ──
        private static ThingDef _smallManaCore;
        private static ThingDef _manaCore;
        private static ThingDef _bigManaCore;
        private static ThingDef _hugeManaCore;
        private static ThingDef _reinforcementCore;
        private static ThingDef _steel;
        private static ThingDef _component;
        private static bool _defsResolved;

        /// <summary>
        /// Lazily resolve ThingDefs. Called once on first use.
        /// </summary>
        private static void ResolveDefsIfNeeded()
        {
            if (_defsResolved) return;
            _smallManaCore = DefDatabase<ThingDef>.GetNamedSilentFail("Isekai_SmallManaCore");
            _manaCore = DefDatabase<ThingDef>.GetNamedSilentFail("Isekai_ManaCore");
            _bigManaCore = DefDatabase<ThingDef>.GetNamedSilentFail("Isekai_BigManaCore");
            _hugeManaCore = DefDatabase<ThingDef>.GetNamedSilentFail("Isekai_HugeManaCore");
            _reinforcementCore = DefDatabase<ThingDef>.GetNamedSilentFail("Isekai_ReinforcementCore");
            _steel = ThingDefOf.Steel;
            _component = ResolveRefinementComponent();
            _defsResolved = true;
        }

        /// <summary>
        /// Resolves the component ThingDef used by refinement from mod settings, so packs that
        /// remove/disable industrial components (e.g. Medieval Overhaul) can point refinement at
        /// their own component. Falls back to ComponentIndustrial if the configured def is
        /// missing or unset, so a typo never bricks refinement.
        /// </summary>
        private static ThingDef ResolveRefinementComponent()
        {
            string name = IsekaiLevelingSettings.RefinementComponentDefName;
            if (!string.IsNullOrEmpty(name))
            {
                var def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                if (def != null) return def;
            }
            return ThingDefOf.ComponentIndustrial;
        }

        /// <summary>The component ThingDef refinement currently consumes (settings-driven).</summary>
        public static ThingDef RefinementComponent
        {
            get
            {
                ResolveDefsIfNeeded();
                return _component;
            }
        }

        /// <summary>
        /// Re-resolve the component def after the player changes the setting at runtime, so the
        /// new component takes effect without a restart.
        /// </summary>
        public static void RefreshRefinementComponent()
        {
            _component = ResolveRefinementComponent();
        }

        // ══════════════════════════════════════════
        //  REFINEMENT SUCCESS / FAILURE RATES
        // ══════════════════════════════════════════

        /// <summary>
        /// Base success chance to reach the given target level.
        /// </summary>
        public static float GetBaseSuccessChance(int targetLevel)
        {
            switch (targetLevel)
            {
                case 1:  return 1.00f;
                case 2:  return 1.00f;
                case 3:  return 0.95f;
                case 4:  return 0.90f;
                case 5:  return 0.80f;
                case 6:  return 0.65f;
                case 7:  return 0.55f;
                case 8:  return 0.45f;
                case 9:  return 0.35f;
                case 10: return 0.25f;
                default: return 0f;
            }
        }

        /// <summary>
        /// Adjusted success chance factoring in crafter skill.
        /// +1% per Crafting skill level above 10 (max +10% at Crafting 20).
        /// </summary>
        public static float GetSuccessChance(int targetLevel, Pawn crafter)
        {
            float baseChance = GetBaseSuccessChance(targetLevel);
            float multiplier = IsekaiLevelingSettings.RefinementSuccessMultiplier;

            if (crafter != null)
            {
                int crafting = crafter.skills?.GetSkill(SkillDefOf.Crafting)?.Level ?? 0;
                int bonusLevels = Mathf.Max(0, crafting - 10);
                baseChance += bonusLevels * 0.01f;
            }

            return Mathf.Clamp01(baseChance * multiplier);
        }

        /// <summary>
        /// Chance of LOSING A LEVEL. This is the rare bad outcome, not the common one.
        ///
        /// A refine has THREE outcomes, and which slot each occupies matters:
        ///
        ///   success    GetBaseSuccessChance  — the item goes up a level
        ///   nothing    the remainder         — materials are spent, the item is untouched
        ///   downgrade  THIS curve            — the item drops a level
        ///
        /// REFINEMENT NO LONGER DESTROYS ANYTHING. Levels +6 to +10 used to carry a 10% to
        /// 45% chance of deleting the item outright — punishing variance on a piece the
        /// player has already sunk reinforcement cores, runes and hours into, and it made
        /// the top half of the ladder something to avoid rather than something to chase.
        ///
        /// Removing destruction was right; folding its probability into DOWNGRADE was not.
        /// That made downgrade `1 - success`, so every single failure cost a level — 75% of
        /// attempts at +10, against 30% before. The nominally gentler system was harsher
        /// than the one it replaced at exactly the levels that hurt most.
        ///
        /// So downgrade now inherits the OLD DESTROY curve verbatim, and the probability
        /// mass that used to be "downgrade" becomes "nothing happens". Losing a level is
        /// therefore exactly as rare as losing the item used to be, and an ordinary failed
        /// refine just costs you the materials:
        ///
        ///        +N     success   nothing   downgrade      (was, after the destroy removal)
        ///        +5      80%       20%         0%          (80 / 20 downgrade)
        ///        +6      65%       25%        10%          (65 / 35 downgrade)
        ///        +8      45%       25%        30%          (45 / 55 downgrade)
        ///       +10      25%       30%        45%          (25 / 75 downgrade)
        ///
        /// Below +6 a failure can never cost a level, which is what makes the early ladder
        /// safe to climb. Returns 0 there.
        /// </summary>
        public static float GetDowngradeChance(int targetLevel)
        {
            switch (targetLevel)
            {
                case 6:  return 0.10f;
                case 7:  return 0.20f;
                case 8:  return 0.30f;
                case 9:  return 0.35f;
                case 10: return 0.45f;
                default: return 0f;
            }
        }

        /// <summary>
        /// Chance the attempt simply fails: materials spent, item untouched.
        ///
        /// Whatever the success and downgrade bands do not claim. Crafter skill and the
        /// RefinementSuccessMultiplier setting push success up, and that eats into THIS
        /// band first — a better smith converts wasted attempts into successes long before
        /// they start displacing downgrades.
        /// </summary>
        public static float GetFailChance(int targetLevel, Pawn crafter = null)
        {
            float success = GetSuccessChance(targetLevel, crafter);
            float downgrade = Mathf.Min(GetDowngradeChance(targetLevel), 1f - success);
            return Mathf.Max(0f, 1f - success - downgrade);
        }

        // ══════════════════════════════════════════
        //  REFINEMENT COST QUERIES
        // ══════════════════════════════════════════

        /// <summary>
        /// Cost structure for a single refinement attempt.
        /// </summary>
        public struct RefineCost
        {
            public ThingDef coreDef;
            public int coreCount;
            public ThingDef secondaryCoreDef;
            public int secondaryCoreCount;
            public int steel;
            public int components;

            public bool RequiresReinforcementCore => coreDef == _reinforcementCore || secondaryCoreDef == _reinforcementCore;
        }

        /// <summary>
        /// Get material cost to refine from (targetLevel-1) to targetLevel.
        /// </summary>
        public static RefineCost GetRefineCost(int targetLevel)
        {
            ResolveDefsIfNeeded();

            switch (targetLevel)
            {
                // Costs were high enough that refinement got skipped rather than used, so the
                // whole ladder came down: roughly a third of the old steel and components,
                // half the huge cores, and a flat ONE reinforcement core per level past +5
                // instead of the old 1/1/2/2/3 ramp. The +5 gate itself is unchanged, since
                // that gate is the point of the system. What changed is that +10 is now a
                // project a colony can finish rather than a nine-elite-drop grind.
                case 1: return new RefineCost { coreDef = _smallManaCore, coreCount = 1, steel = 20 };
                case 2: return new RefineCost { coreDef = _smallManaCore, coreCount = 2, steel = 30 };
                case 3: return new RefineCost { coreDef = _manaCore, coreCount = 1, steel = 40, components = 1 };
                case 4: return new RefineCost { coreDef = _manaCore, coreCount = 1, steel = 60, components = 1 };
                case 5: return new RefineCost { coreDef = _bigManaCore, coreCount = 1, steel = 80, components = 2 };
                case 6: return new RefineCost
                {
                    coreDef = _reinforcementCore, coreCount = 1,
                    secondaryCoreDef = _manaCore, secondaryCoreCount = 1,
                    steel = 100
                };
                case 7: return new RefineCost
                {
                    coreDef = _reinforcementCore, coreCount = 1,
                    secondaryCoreDef = _bigManaCore, secondaryCoreCount = 1,
                    steel = 125
                };
                case 8: return new RefineCost
                {
                    coreDef = _reinforcementCore, coreCount = 1,
                    secondaryCoreDef = _bigManaCore, secondaryCoreCount = 1,
                    steel = 150
                };
                case 9: return new RefineCost
                {
                    coreDef = _reinforcementCore, coreCount = 1,
                    secondaryCoreDef = _hugeManaCore, secondaryCoreCount = 1,
                    steel = 200
                };
                case 10: return new RefineCost
                {
                    coreDef = _reinforcementCore, coreCount = 1,
                    secondaryCoreDef = _hugeManaCore, secondaryCoreCount = 2,
                    steel = 250
                };
                default: return default;
            }
        }

        /// <summary>
        /// Check if the colony (map) has enough materials for a refinement.
        /// </summary>
        public static bool HasMaterials(Map map, RefineCost cost)
        {
            if (map == null) return false;

            if (cost.coreDef != null && cost.coreCount > 0)
            {
                if (CountOnMap(map, cost.coreDef) < cost.coreCount) return false;
            }
            if (cost.secondaryCoreDef != null && cost.secondaryCoreCount > 0)
            {
                if (CountOnMap(map, cost.secondaryCoreDef) < cost.secondaryCoreCount) return false;
            }
            if (cost.steel > 0 && CountOnMap(map, _steel) < cost.steel) return false;
            if (cost.components > 0 && CountOnMap(map, _component) < cost.components) return false;

            return true;
        }

        /// <summary>
        /// Consume materials from the map for a refinement attempt.
        /// </summary>
        public static void ConsumeMaterials(Map map, RefineCost cost)
        {
            if (map == null) return;

            if (cost.coreDef != null && cost.coreCount > 0)
                ConsumeFromMap(map, cost.coreDef, cost.coreCount);
            if (cost.secondaryCoreDef != null && cost.secondaryCoreCount > 0)
                ConsumeFromMap(map, cost.secondaryCoreDef, cost.secondaryCoreCount);
            if (cost.steel > 0)
                ConsumeFromMap(map, _steel, cost.steel);
            if (cost.components > 0)
                ConsumeFromMap(map, _component, cost.components);
        }

        internal static int CountOnMap(Map map, ThingDef def)
        {
            if (def == null || map == null) return 0;
            int total = 0;
            foreach (Thing thing in map.listerThings.ThingsOfDef(def))
            {
                if (thing.IsForbidden(Faction.OfPlayer)) continue;
                // Only count items stored in a stockpile / storage zone
                if (!thing.IsInValidStorage()) continue;
                total += thing.stackCount;
            }
            return total;
        }

        private static void ConsumeFromMap(Map map, ThingDef def, int count)
        {
            if (def == null || count <= 0) return;

            int remaining = count;
            // Snapshot to avoid collection-modified exception when destroying items
            var things = map.listerThings.ThingsOfDef(def).ToList();
            foreach (Thing thing in things)
            {
                if (remaining <= 0) break;
                if (thing.IsForbidden(Faction.OfPlayer)) continue;
                if (!thing.IsInValidStorage()) continue;

                int take = Mathf.Min(thing.stackCount, remaining);
                thing.SplitOff(take).Destroy();
                remaining -= take;
            }
        }

        // ══════════════════════════════════════════
        //  REFINEMENT STAT BONUSES
        // ══════════════════════════════════════════

        /// <summary>
        /// Melee damage multiplier bonus for a refinement level.
        /// +8% per level → +80% at +10.
        /// </summary>
        public static float GetMeleeDamageBonus(int level)
        {
            return level * 0.08f;
        }

        /// <summary>
        /// Melee attack speed bonus (cooldown reduction).
        /// +3% per level → +30% at +10.
        /// </summary>
        public static float GetMeleeSpeedBonus(int level)
        {
            return level * 0.03f;
        }

        /// <summary>
        /// Weapon mass reduction (melee weapons get lighter with refinement).
        /// -3% per level → -30% at +10.
        /// </summary>
        public static float GetWeaponMassReduction(int level)
        {
            return level * 0.03f;
        }

        /// <summary>
        /// Ranged weapon damage bonus.
        /// +5% per level → +50% at +10.
        /// </summary>
        public static float GetRangedDamageBonus(int level)
        {
            return level * 0.05f;
        }

        /// <summary>
        /// Ranged cooldown reduction factor for a refinement level.
        /// -5% per level → -50% at +10. Applied as multiplier reduction.
        /// </summary>
        public static float GetRangedCooldownReduction(int level)
        {
            return level * 0.05f;
        }

        /// <summary>
        /// Ranged accuracy bonus.
        /// +3% per level → +30% at +10.
        /// </summary>
        public static float GetRangedAccuracyBonus(int level)
        {
            return level * 0.03f;
        }

        /// <summary>
        /// Armor rating bonus for a refinement level.
        /// +6% per level → +60% at +10.
        /// </summary>
        public static float GetArmorBonus(int level)
        {
            return level * 0.06f;
        }

        /// <summary>
        /// Armor move speed bonus.
        /// +2.5% per level → +25% at +10.
        /// </summary>
        public static float GetArmorMoveSpeedBonus(int level)
        {
            return level * 0.025f;
        }

        /// <summary>
        /// Armor mass reduction.
        /// -3% per level → -30% at +10.
        /// </summary>
        public static float GetArmorMassReduction(int level)
        {
            return level * 0.03f;
        }

        /// <summary>
        /// Armor/apparel MaxHitPoints bonus from refinement.
        /// +10% per level → +100% at +10.
        /// Compensates for higher DPS from the mod causing gear to break too quickly.
        /// </summary>
        public static float GetArmorHPBonus(int level)
        {
            // Quadratic, not linear. The original +10%/level topped out at +100%
            // (2x HP) at +10, which is nowhere near enough late: melee power across
            // the IsekaiCreatures roster runs ~6 at rank F to ~95 median (120 peak)
            // at SS/SSS/Nation, so incoming damage - and therefore durability burned
            // per hit - scales roughly 16x while gear only doubled. Armour shredded.
            //
            // The quadratic term has since been raised from 0.045 to 0.11, roughly
            // doubling the payoff at every level and taking +10 from 6.5x to 13x HP.
            // Two things drove that. Gear at 6.5x was still losing to 16x damage
            // growth, so reinforcement was slowing the shredding rather than stopping
            // it. And wild creatures now carry their species rank at full strength -
            // an SS thrumbo hits for 2.0x where the old dice roll usually made it an
            // F - so incoming damage climbed again after that 6.5x was chosen.
            //
            // The curve stays deliberately gentle early and steep late, so it barely
            // moves low-level balance and does its work exactly where the high-rank
            // creatures live. It accelerates hardest past +5, which is where
            // Reinforcement Cores become mandatory - the durability payoff lines up
            // with the material gate.
            //
            //   +1  +21%     +4  +216%    +7  +609%    +10  +1200%  (13x HP)
            //   +2  +64%     +5  +325%    +8  +784%
            //   +3  +129%    +6  +456%    +9  +981%
            //
            // Sanity check against the roster: a mid-game player in +3 gear meets
            // rank C-B (20-32 power); an endgame player in +10 meets SS-Nation
            // (95-120). Damage grows ~3.7x between those points while HP grows 13x,
            // and refinement separately adds +60% armour rating at +10, so a fully
            // reinforced piece now outlasts the damage curve instead of chasing it.
            //
            // Repairs do not get more expensive as a result: GetRepairEssenceCost
            // charges on the MISSING FRACTION, not on absolute points.
            return 0.10f * level + 0.11f * level * level;
        }

        // ══════════════════════════════════════════
        //  REFINEMENT EXECUTION
        // ══════════════════════════════════════════

        /// <summary>
        /// Result of a refinement attempt. There is no Destroyed outcome any more: the worst
        /// a refine can do is drop the item one level, and that is the RARE outcome — most
        /// failures are <see cref="Failed"/>, which costs only the materials.
        /// </summary>
        public enum RefineResult
        {
            Success,
            /// <summary>Nothing happened. Materials spent, refinement level unchanged.</summary>
            Failed,
            Downgrade
        }

        /// <summary>
        /// Attempt to refine an item. Consumes materials and rolls for success/failure.
        /// Returns the result. The caller is responsible for applying the outcome.
        /// </summary>
        public static RefineResult AttemptRefinement(Thing item, Map map, Pawn crafter)
        {
            var comp = item?.TryGetComp<CompForgeEnhancement>();
            // Nothing was rolled and nothing was spent, so this is a no-op, not a penalty.
            // Reporting Downgrade here used to flash "Failed... -> +N" at a player who had
            // simply run out of materials.
            if (comp == null || !comp.CanRefine()) return RefineResult.Failed;

            int targetLevel = comp.refinementLevel + 1;
            RefineCost cost = GetRefineCost(targetLevel);

            // God mode: skip material check and consumption
            bool godMode = Prefs.DevMode && DebugSettings.godMode;
            if (!godMode)
            {
                if (!HasMaterials(map, cost)) return RefineResult.Failed;
                ConsumeMaterials(map, cost);
            }

            // Roll for success
            float successChance = GetSuccessChance(targetLevel, crafter);
            float roll = Rand.Value;

            // Refinement moves MaxHitPoints (the whole point of the durability curve),
            // but HitPoints does not follow a stat on its own. Without adjustment, every
            // successful refine INSTANTLY dropped the item's condition percentage (+7 to
            // +8 alone reads as 100% falling to ~78%), which made reinforcement look like
            // it damaged the gear, and a downgrade left HitPoints above the shrunken
            // maximum. Preserve the CONDITION FRACTION across the change instead: a
            // pristine item stays pristine at the new ceiling, a worn one stays exactly
            // as worn as it was. Damage is neither healed for free nor invented.
            float conditionFrac = (float)item.HitPoints / Mathf.Max(1, LiveMaxHitPoints(item));

            if (roll < successChance)
            {
                comp.refinementLevel = targetLevel;
                ApplyCondition(item, conditionFrac);
                return RefineResult.Success;
            }

            // Not a success. Split the remaining probability into the rare level loss and
            // the ordinary wasted attempt. Clamping against (1 - success) keeps the two
            // bands from overlapping once crafter skill or the settings multiplier has
            // pushed success high; the surplus is taken out of the "nothing" band first.
            float downgradeChance = Mathf.Min(GetDowngradeChance(targetLevel), 1f - successChance);
            if (roll >= successChance + downgradeChance)
            {
                // Materials are already spent. The item is untouched.
                return RefineResult.Failed;
            }

            // The item is never destroyed — see GetDowngradeChance. It loses a level and
            // keeps its condition fraction, and the materials are already spent.
            if (comp.refinementLevel > 0)
            {
                comp.refinementLevel--;
                ApplyCondition(item, conditionFrac);
            }

            return RefineResult.Downgrade;
        }

        /// <summary>
        /// MaxHitPoints read WITHOUT the stat cache.
        ///
        /// THIS IS THE WHOLE FIX. Thing.MaxHitPoints is
        /// <c>GetStatValue(MaxHitPoints, applyPostProcess: true, cacheStaleAfterTicks: 10)</c>,
        /// so for ten ticks after a refine it still returns the PRE-refine maximum. The
        /// condition-preserving code above was reading that stale number, computing
        /// "new HP = old max x fraction", and so leaving HitPoints untouched — then the
        /// cache expired, the real maximum jumped, and the item's condition visibly
        /// collapsed anyway. That is the bug players reported as "refining ruins my gear".
        ///
        /// Passing the default cacheStaleAfterTicks of -1 skips the cache entirely and
        /// recomputes, and StatWorker refreshes its cached entry as a side effect, so
        /// later Thing.MaxHitPoints reads are correct immediately too.
        /// </summary>
        public static int LiveMaxHitPoints(Thing item)
        {
            if (item == null) return 1;
            return Mathf.Max(1, Mathf.RoundToInt(item.GetStatValue(StatDefOf.MaxHitPoints)));
        }

        /// <summary>Set HitPoints to a fraction of the item's CURRENT (live) maximum.</summary>
        /// <summary>
        /// Bring an item's points up to its CURRENT maximum.
        ///
        /// Call this after raising an item's refinement level or socketing a Fortitude
        /// rune on freshly created gear. Refinement multiplies MaxHitPoints (x1.15 at +1
        /// up to x6.5 at +10) but HitPoints is a stored integer that follows nothing, so
        /// an item built at the base maximum and then refined is left sitting at ~15% of
        /// its new ceiling — it reads as battered loot the moment a player looks at it.
        ///
        /// Only for gear being CREATED. To move an already-owned item across a refinement
        /// change, preserve the condition fraction instead (see AttemptRefinement) so a
        /// worn item stays worn rather than being silently repaired for free.
        /// </summary>
        public static void FillToMaxCondition(Thing item)
        {
            if (item == null || item.def == null || !item.def.useHitPoints) return;
            item.HitPoints = LiveMaxHitPoints(item);
        }

        private static void ApplyCondition(Thing item, float conditionFrac)
        {
            if (item == null) return;
            int max = LiveMaxHitPoints(item);
            item.HitPoints = Mathf.Clamp(Mathf.RoundToInt(max * conditionFrac), 1, max);
        }

        // ══════════════════════════════════════════
        //  REPAIR
        // ══════════════════════════════════════════

        private static ThingDef _manaEssence;

        private static ThingDef ManaEssenceDef
        {
            get
            {
                if (_manaEssence == null)
                    _manaEssence = DefDatabase<ThingDef>.GetNamedSilentFail("Isekai_ManaEssence");
                return _manaEssence;
            }
        }

        /// <summary>
        /// Calculates how much Mana Essence is needed to fully repair an item.
        /// 1 essence per 20% HP missing, minimum 1 if damaged at all.
        /// </summary>
        public static int GetRepairEssenceCost(Thing item)
        {
            if (item == null) return 0;
            int max = LiveMaxHitPoints(item);
            if (item.HitPoints >= max) return 0;
            float missingFraction = 1f - (float)item.HitPoints / max;
            return Mathf.Max(1, Mathf.CeilToInt(missingFraction * 5f));
        }

        /// <summary>
        /// Returns true if the item is damaged and can be repaired.
        /// Uses the live maximum so a just-refined item is judged against its new ceiling
        /// rather than the one the stat cache is still holding.
        /// </summary>
        public static bool NeedsRepair(Thing item)
        {
            return item != null && !item.Destroyed && item.HitPoints < LiveMaxHitPoints(item);
        }

        /// <summary>
        /// Repairs the item to full HP, consuming Mana Essence from the map.
        /// Returns true if repair succeeded.
        /// </summary>
        public static bool RepairItem(Thing item, Map map)
        {
            if (!NeedsRepair(item)) return false;
            if (ManaEssenceDef == null) return false;

            int cost = GetRepairEssenceCost(item);
            bool godMode = Prefs.DevMode && DebugSettings.godMode;

            if (!godMode)
            {
                if (CountOnMap(map, ManaEssenceDef) < cost) return false;
                ConsumeFromMap(map, ManaEssenceDef, cost);
            }

            item.HitPoints = LiveMaxHitPoints(item);
            return true;
        }
    }
}
