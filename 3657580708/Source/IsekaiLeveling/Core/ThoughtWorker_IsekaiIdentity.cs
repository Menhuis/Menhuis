using System.Collections.Generic;
using RimWorld;
using Verse;
using IsekaiLeveling.Forge;
using IsekaiLeveling.MobRanking;

namespace IsekaiLeveling
{
    /// <summary>
    /// Situational mood thoughts driven by the pawn's Isekai identity — progression pressure,
    /// gear standing, rank standing in the colony, and how well their current activity matches
    /// their constellation. One worker handles every def via a defName switch (matching the
    /// existing ThoughtWorker_IsekaiTraitMood pattern).
    ///
    /// Perf: ThoughtWorkers are polled regularly for every colonist, so the colony-wide rank
    /// scan is cached and refreshed at most every COLONY_CACHE_TICKS.
    /// </summary>
    public class ThoughtWorker_IsekaiIdentity : ThoughtWorker
    {
        // Idle-progression thresholds (ticks). 60000 ticks = 1 in-game day.
        private const int UNSPENT_POINTS_GRACE = 120000;   // ~2 days sitting on unspent points
        private const int STAGNATION_TICKS = 600000;       // ~10 days without a level
        private const int NO_COMBAT_TICKS = 900000;        // ~15 days without a kill

        private const int REFINE_WORTHY = 5;               // +5 or better feels worthy
        private const int COLONY_CACHE_TICKS = 2500;

        // ── Cached colony rank spread (per map) ──
        private static readonly Dictionary<int, (int tick, int max, int min, int count)> ColonyRankCache
            = new Dictionary<int, (int, int, int, int)>();

        /// <summary>Constellations whose calling is battle rather than labour.</summary>
        private static readonly HashSet<string> CombatTrees = new HashSet<string>
        {
            "Knight", "Duelist", "Berserker", "Paladin",
        };

        /// <summary>Work types that a battle-born constellation resents doing.</summary>
        private static readonly HashSet<string> MenialWork = new HashSet<string>
        {
            "Cleaning", "Hauling",
        };

        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p == null || !p.RaceProps.Humanlike) return ThoughtState.Inactive;
            if (!IsekaiLevelingSettings.enableIsekaiMoodThoughts) return ThoughtState.Inactive;

            // GUESTS DO NOT LIVE HERE. Every thought in this worker is about a pawn's
            // standing in YOUR colony: unspent points, stagnation, who outranks whom,
            // being made to haul. A trader stopping for a day has no stake in any of it,
            // and arriving pre-annoyed made caravans read as hostile and put visitors a
            // step closer to breaking during a psychic drone. Colonists (and slaves, who
            // do live here) still feel all of it.
            if (IsekaiLevelingSettings.MoodThoughtsColonistsOnly && !IsColonyMember(p))
                return ThoughtState.Inactive;

            var comp = IsekaiComponent.GetCached(p);
            if (comp == null) return ThoughtState.Inactive;

            switch (def.defName)
            {
                case "Isekai_UntappedPotential": return UntappedPotential(comp);
                case "Isekai_Stagnating": return Stagnating(comp);
                case "Isekai_WorthyWeapon": return WeaponState(p, comp, wantWorthy: true);
                case "Isekai_BeneathMyRank": return WeaponState(p, comp, wantWorthy: false);
                case "Isekai_InspiredByLegend": return ColonyStanding(p, comp, "inspired");
                case "Isekai_Overshadowed": return ColonyStanding(p, comp, "overshadowed");
                case "Isekai_PrideOfStrongest": return ColonyStanding(p, comp, "strongest");
                case "Isekai_InMyElement": return InMyElement(p, comp);
                case "Isekai_BeneathMe": return BeneathMe(p, comp);
                case "Isekai_UnfulfilledCalling": return UnfulfilledCalling(p, comp);
            }
            return ThoughtState.Inactive;
        }

        // ────────────────────── A. Progression pressure ──────────────────────

        private static ThoughtState UntappedPotential(IsekaiComponent comp)
        {
            if (!HasSpendablePoints(comp)) return ThoughtState.Inactive;

            // Only nags once the points have gone unspent for a while.
            int since = Find.TickManager.TicksGame - comp.lastPointsGainedTick;
            return since >= UNSPENT_POINTS_GRACE ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
        }

        /// <summary>
        /// Points the player could spend this minute. The thought used to count any
        /// unspent point, and some cannot be spent: the star points of levels 5 and 10
        /// wait for the first class at level 11, so every colonist carried -4 for most
        /// of those levels with nothing the player could do about it (report); a prisoner
        /// earns nothing and is not the player's to build; a stat at its cap takes no more.
        /// </summary>
        private static bool HasSpendablePoints(IsekaiComponent comp)
        {
            Pawn pawn = comp.Pawn;
            if (pawn?.Faction == null || !pawn.Faction.IsPlayer) return false;

            if ((comp.stats?.availableStatPoints ?? 0) > 0)
            {
                int cap = IsekaiStatAllocation.GetEffectiveMaxStat();
                for (int s = 0; s < 6; s++)
                    if (comp.stats.GetStat((IsekaiStatType)s) < cap) return true;
            }

            var tree = comp.passiveTree;
            if (tree == null || tree.availablePoints <= 0) return false;
            if (IsekaiTraitHelper.HasTrait(pawn, IsekaiTraitHelper.HollowCore)) return false;
            return !string.IsNullOrEmpty(tree.assignedTree)
                   || comp.Level >= SkillTree.PassiveTreeTracker.FirstClassLevel;
        }

        private static ThoughtState Stagnating(IsekaiComponent comp)
        {
            if (comp.lastLevelUpTick <= 0) return ThoughtState.Inactive;   // never levelled yet — no nag
            int since = Find.TickManager.TicksGame - comp.lastLevelUpTick;
            return since >= STAGNATION_TICKS ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
        }

        // ────────────────────── C. Gear standing ──────────────────────

        /// <summary>
        /// A member of this colony rather than a guest: colonists, and slaves and prisoners
        /// who are here for the duration. Quest lodgers and traders are not.
        /// </summary>
        private static bool IsColonyMember(Pawn p)
        {
            if (p.IsColonist) return true;
            if (p.IsSlaveOfColony) return true;
            if (p.IsPrisonerOfColony) return true;
            return false;
        }

        private static ThoughtState WeaponState(Pawn p, IsekaiComponent comp, bool wantWorthy)
        {
            ThingWithComps weapon = p.equipment?.Primary;
            if (weapon == null) return ThoughtState.Inactive;

            // A weapon with no forge comp CANNOT be refined at all, so there is no higher
            // tier for the pawn to be falling short of. Judging it as "unrefined" is what
            // produced the -4 on gear that has no upgrade path, which is a complaint about
            // nothing. Missing comp means no opinion either way.
            var forge = weapon.GetComp<CompForgeEnhancement>();
            if (forge == null) return ThoughtState.Inactive;
            int refine = forge.refinementLevel;

            if (wantWorthy)
                return refine >= REFINE_WORTHY ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;

            // "Beneath my rank" — only A+ pawns are snobbish, and only about unrefined gear.
            // Players who find gear snobbery more nagging than characterful switch it off in
            // the Moods tab (IsekaiMoodGate).
            if (comp.GetRank() < MobRankTier.A) return ThoughtState.Inactive;
            return refine <= 0 ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
        }

        // ────────────────────── E. Standing in the colony ──────────────────────

        private static ThoughtState ColonyStanding(Pawn p, IsekaiComponent comp, string which)
        {
            Map map = p.MapHeld;
            if (map == null) return ThoughtState.Inactive;

            var (max, min, count) = GetColonyRanks(map);
            if (count < 2) return ThoughtState.Inactive;   // needs someone to compare against

            int mine = (int)comp.GetRank();

            switch (which)
            {
                case "inspired":
                    // Someone S+ is around, and it isn't me.
                    return (max >= (int)MobRankTier.S && mine < max)
                        ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;

                case "overshadowed":
                    // I'm the weakest, and the gap is embarrassing (2+ tiers).
                    return (mine == min && max - mine >= 2)
                        ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;

                case "strongest":
                    // I'm the strongest by a clear margin.
                    return (mine == max && mine - min >= 2)
                        ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
            }
            return ThoughtState.Inactive;
        }

        /// <summary>Cached (max, min, count) rank spread of free colonists on a map.</summary>
        private static (int max, int min, int count) GetColonyRanks(Map map)
        {
            int now = Find.TickManager.TicksGame;
            if (ColonyRankCache.TryGetValue(map.uniqueID, out var cached) && now - cached.tick < COLONY_CACHE_TICKS)
                return (cached.max, cached.min, cached.count);

            int max = -1, min = int.MaxValue, count = 0;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                var c = IsekaiComponent.GetCached(colonists[i]);
                if (c == null) continue;
                int r = (int)c.GetRank();
                if (r > max) max = r;
                if (r < min) min = r;
                count++;
            }
            if (count == 0) { max = 0; min = 0; }

            ColonyRankCache[map.uniqueID] = (now, max, min, count);
            return (max, min, count);
        }

        public static void ClearCaches() => ColonyRankCache.Clear();

        // ────────────────────── F. Class identity ──────────────────────

        private static ThoughtState InMyElement(Pawn p, IsekaiComponent comp)
        {
            string tree = comp.passiveTree?.assignedTree;
            if (string.IsNullOrEmpty(tree)) return ThoughtState.Inactive;

            // Battle-born constellations feel it in a fight, not at a workbench.
            if (CombatTrees.Contains(tree))
            {
                bool fighting = p.Drafted || p.mindState?.enemyTarget != null;
                return fighting ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
            }

            string work = CurrentWorkType(p);
            if (work == null) return ThoughtState.Inactive;

            bool matches = false;
            switch (tree)
            {
                case "Crafter": matches = work == "Crafting" || work == "Smithing" || work == "Tailoring" || work == "Art"; break;
                case "Sage": matches = work == "Research"; break;
                case "Mage": matches = work == "Research"; break;
                case "Ranger": matches = work == "Hunting"; break;
                case "Beastmaster": matches = work == "Handling"; break;
                case "Alchemist": matches = work == "Doctor" || work == "Cooking"; break;
                case "Leader": matches = work == "Warden"; break;
                case "Survivor": matches = work == "Growing" || work == "Mining" || work == "PlantCutting"; break;
            }
            return matches ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
        }

        private static ThoughtState BeneathMe(Pawn p, IsekaiComponent comp)
        {
            string tree = comp.passiveTree?.assignedTree;
            if (string.IsNullOrEmpty(tree) || !CombatTrees.Contains(tree)) return ThoughtState.Inactive;
            if (comp.GetRank() < MobRankTier.B) return ThoughtState.Inactive;  // only once they're somebody

            string work = CurrentWorkType(p);
            return (work != null && MenialWork.Contains(work))
                ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
        }

        private static ThoughtState UnfulfilledCalling(Pawn p, IsekaiComponent comp)
        {
            string tree = comp.passiveTree?.assignedTree;
            if (string.IsNullOrEmpty(tree) || !CombatTrees.Contains(tree)) return ThoughtState.Inactive;
            if (comp.lastCombatTick <= 0) return ThoughtState.Inactive;   // never fought — no expectation yet

            int since = Find.TickManager.TicksGame - comp.lastCombatTick;
            return since >= NO_COMBAT_TICKS ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
        }

        /// <summary>defName of the work type the pawn is currently doing, or null.</summary>
        private static string CurrentWorkType(Pawn p)
        {
            return p.CurJob?.workGiverDef?.workType?.defName;
        }
    }
}
