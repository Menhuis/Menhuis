using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace IsekaiLeveling.SkillTree
{
    /// <summary>
    /// Auto-assigns class trees and unlocks nodes for NPC pawns based on their level.
    /// Called during pawn generation so NPCs arrive with class progression proportional
    /// to their power level.
    ///
    /// Progression rules:
    ///   Level  1–10  (F/E):   No class assigned.
    ///   Level 11–100 (D–A):   1 random class, points spent via BFS walk.
    ///   Level 101–200 (S):    1 class + 25% chance of a 2nd class (30% points to 2nd).
    ///   Level 201–400 (SS):   1 class + 50% chance of a 2nd class (40% points to 2nd).
    ///   Level 401+   (SSS):   1 class + 75% chance of a 2nd class (45% points to 2nd).
    ///
    /// Class selection is stat-weighted when a pawn's IsekaiStatAllocation is provided:
    ///   each class has a primary and secondary stat affinity; higher values in those
    ///   stats raise the class's selection weight, so a STR-heavy pawn is far more
    ///   likely to become a Knight or Berserker than a Sage.
    /// </summary>
    public static class TreeAutoAssigner
    {
        private static readonly Random rng = new Random();

        // Implemented classes — must match the isImplemented check in the UI.
        private static readonly string[] ImplementedClasses =
        {
            "Knight", "Mage", "Paladin", "Sage", "Ranger",
            "Duelist", "Crafter", "Leader", "Survivor",
            "Berserker", "Alchemist", "Beastmaster"
        };

        // Primary and secondary stat affinities per class.
        // Primary contributes 3× weight, secondary contributes 1×.
        // All values are relative to BASE_STAT_VALUE (5); excess drives the weight up.
        private static readonly Dictionary<string, (IsekaiStatType primary, IsekaiStatType secondary)> ClassStatAffinity =
            new Dictionary<string, (IsekaiStatType, IsekaiStatType)>
        {
            { "Knight",      (IsekaiStatType.Strength,     IsekaiStatType.Vitality)      },
            { "Berserker",   (IsekaiStatType.Strength,     IsekaiStatType.Strength)      }, // double-weight STR
            { "Duelist",     (IsekaiStatType.Dexterity,    IsekaiStatType.Strength)      },
            { "Ranger",      (IsekaiStatType.Dexterity,    IsekaiStatType.Wisdom)        },
            { "Paladin",     (IsekaiStatType.Vitality,     IsekaiStatType.Charisma)      },
            { "Survivor",    (IsekaiStatType.Vitality,     IsekaiStatType.Dexterity)     },
            { "Mage",        (IsekaiStatType.Intelligence, IsekaiStatType.Wisdom)        },
            { "Alchemist",   (IsekaiStatType.Intelligence, IsekaiStatType.Wisdom)        },
            { "Crafter",     (IsekaiStatType.Intelligence, IsekaiStatType.Dexterity)     },
            { "Sage",        (IsekaiStatType.Wisdom,       IsekaiStatType.Intelligence)  },
            { "Beastmaster", (IsekaiStatType.Wisdom,       IsekaiStatType.Charisma)      },
            { "Leader",      (IsekaiStatType.Charisma,     IsekaiStatType.Wisdom)        },
        };

        /// <summary>
        /// The constellations that fit each combat role. A pawn's role already decided where
        /// its stat points went (see <see cref="PawnRoleStats"/>); routing the constellation
        /// through the same role is what makes the whole archetype read as one thing —
        /// weapon, stats and constellation all agreeing.
        ///
        /// Stat weighting alone was not enough. Role shaping leaves 25% of points spread over
        /// the four non-role stats, which at high level is ~19 points each — enough to give
        /// every irrelevant class a real share. Measured on a shaped melee pawn at level 308,
        /// a martial constellation won only 76% of the time, so roughly one raider in four
        /// swung a greatsword while wearing a Sage or Leader constellation.
        /// </summary>
        /// Each entry carries a weight multiplier on top of the stat weighting, because stat
        /// affinity alone CANNOT separate two classes that share a primary stat. Ranger and
        /// Duelist are both DEX-primary, so on a shaped ranged pawn they scored 69 and 69 —
        /// a dead tie — and Duelist took a third of all archers despite its tree being
        /// 36 MeleeDodge / 34 MeleeDamage / 32 MeleeHitChance and not one shooting node.
        /// The weapon is what actually separates them, and only the role knows the weapon.
        ///
        /// Membership is set from what each tree GIVES, not from what its name suggests:
        ///   Ranger    ShootingAccuracy 32, AimingDelay 23   -> the only true ranged tree
        ///   Duelist   melee dodge/damage/hit                -> melee only, removed from Ranged
        ///   Knight    MeleeDamage 23, MaxHealth 17, Armor 10
        ///   Berserker MeleeDamage 17
        ///   Paladin   MaxHealth 20, Armor 18, Social 11
        ///   Survivor  ImmunityGain 25, MaxHealth 14         -> no combat skill at all, so it
        ///                                                      fits any role as a low-weight
        ///                                                      generalist rather than a pick
        ///   Crafter   WorkSpeed 36, ResearchSpeed 23
        ///   Mage      ResearchSpeed 17, Psychic 6
        ///   Alchemist WorkSpeed 14, ImmunityGain 7
        ///   Sage      ResearchSpeed 16, Social 11
        ///   Leader    SocialImpact 29, Negotiation 28
        ///   Beastmaster Animal 16
        private static readonly Dictionary<IsekaiPawnRole, (string cls, float weight)[]> RoleClassPools =
            new Dictionary<IsekaiPawnRole, (string, float)[]>
        {
            { IsekaiPawnRole.Melee,   new[] { ("Knight", 1.0f), ("Berserker", 1.0f), ("Duelist", 0.9f),
                                              ("Paladin", 0.7f), ("Survivor", 0.35f) } },
            { IsekaiPawnRole.Ranged,  new[] { ("Ranger", 3.0f), ("Survivor", 0.35f) } },
            { IsekaiPawnRole.Scholar, new[] { ("Crafter", 1.0f), ("Mage", 1.0f), ("Alchemist", 0.9f),
                                              ("Sage", 0.8f), ("Survivor", 0.2f) } },
            { IsekaiPawnRole.Speaker, new[] { ("Leader", 2.5f), ("Sage", 0.7f), ("Beastmaster", 0.6f) } },
            { IsekaiPawnRole.Healer,  new[] { ("Alchemist", 1.6f), ("Sage", 1.2f), ("Mage", 0.8f),
                                              ("Beastmaster", 0.5f) } },
        };

        /// <summary>
        /// How often the constellation is drawn from the pawn's role pool. The remainder falls
        /// through to the old stat-weighted pick across every class, which is deliberate: a
        /// world where every swordsman is a Knight is as flat as one where the class is random.
        /// Mirrors the oddball rate <see cref="PawnRoleStats"/> uses for the same reason.
        /// </summary>
        private const double ROLE_FIT_CHANCE = 0.85;

        /// <summary>
        /// Main entry point. Assigns a class tree and unlocks nodes for a pawn
        /// based on its level. The pawn's <see cref="PassiveTreeTracker.availablePoints"/>
        /// is set to 0 after allocation (all points are "spent").
        /// Safe to call on pawns that already have a tree — it will skip them.
        /// Pass <paramref name="stats"/> to enable stat-weighted class selection;
        /// omit or pass null for a uniformly random pick.
        /// </summary>
        /// <param name="pawn">
        /// Optional. When supplied, the constellation is drawn from the pawn's role pool
        /// most of the time, so the class agrees with the weapon it carries and the stats
        /// that were shaped from it.
        /// </param>
        public static void AssignTreeProgression(PassiveTreeTracker tracker, int level, IsekaiStatAllocation stats = null, Pawn pawn = null)
        {
            if (tracker == null) return;
            if (level < 11) return; // Below D rank — no class
            if (!string.IsNullOrEmpty(tracker.assignedTree)) return; // Already has a class
            if (pawn != null)
            {
                var forgeComp = IsekaiComponent.GetCached(pawn);
                if (forgeComp != null && forgeComp.forgeLocked) return; // authored: tree is whatever the author set
                // "Cannot unlock any constellation nodes": traits are rolled for NPCs too,
                // and one recruited with a class was the reported colonist over again.
                if (IsekaiTraitHelper.HasTrait(pawn, IsekaiTraitHelper.HollowCore)) return;
            }

            // Total passive points this pawn should have = 1 per 5 levels
            int totalPoints = level / 5;

            // ── Determine multi-class eligibility ──
            bool multiClass = false;
            float secondaryShare = 0f;

            if (level >= 401) // SSS
            {
                multiClass = rng.NextDouble() < 0.75;
                secondaryShare = 0.45f;
            }
            else if (level >= 201) // SS
            {
                multiClass = rng.NextDouble() < 0.50;
                secondaryShare = 0.40f;
            }
            else if (level >= 101) // S
            {
                multiClass = rng.NextDouble() < 0.25;
                secondaryShare = 0.30f;
            }

            // ── Pick classes (role-preferred, then stat-weighted within whatever pool) ──
            var pool = RolePoolFor(pawn);
            string primaryClass = PickClass(null, stats, pool);
            // The secondary re-rolls the role check independently, so a multiclass pawn can
            // come out Knight/Berserker or, now and then, the spellblade: Knight/Mage.
            string secondaryClass = multiClass ? PickClass(primaryClass, stats, RolePoolFor(pawn)) : null;

            // ── Distribute points ──
            int secondaryPoints = multiClass ? (int)(totalPoints * secondaryShare) : 0;
            int primaryPoints = totalPoints - secondaryPoints;

            // ── Assign primary tree ──
            var primaryTree = FindTree(primaryClass);
            if (primaryTree == null) return;

            tracker.assignedTree = primaryClass;
            SpendPointsOnTree(tracker, primaryTree, primaryPoints);

            // ── Assign secondary tree (if multi-class) ──
            if (multiClass && secondaryClass != null)
            {
                var secondaryTree = FindTree(secondaryClass);
                if (secondaryTree != null)
                {
                    SpendPointsOnTree(tracker, secondaryTree, secondaryPoints);
                }
            }

            // All points were "spent" — leave 0 available
            tracker.availablePoints = 0;
        }

        /// <summary>
        /// Auto-spend any accumulated (unspent) star points for an NPC that already
        /// has a class tree. Called on level-up so NPCs keep growing their constellation.
        /// Does nothing if the pawn has no assigned tree or no available points.
        /// </summary>
        public static void AutoSpendAccumulated(PassiveTreeTracker tracker)
        {
            if (tracker == null) return;
            if (string.IsNullOrEmpty(tracker.assignedTree)) return;
            if (tracker.availablePoints <= 0) return;

            var tree = FindTree(tracker.assignedTree);
            if (tree == null) return;

            int budget = tracker.availablePoints;
            SpendPointsOnTree(tracker, tree, budget);
            tracker.availablePoints = 0;
        }

        /// <summary>
        /// Picks a class, optionally excluding one.
        /// When <paramref name="stats"/> is provided, selection is weighted by stat affinity:
        /// each class gets a base weight of 10 plus (primaryStat - BASE) * 3 + (secondaryStat - BASE) * 1.
        /// This means high-STR pawns strongly favour Knight/Berserker, high-CHA favours Leader, etc.,
        /// while every class still retains a minimum chance.
        /// Falls back to uniform random when stats are null.
        /// </summary>
        /// <summary>
        /// The class pool to draw from: the pawn's role pool most of the time, otherwise null
        /// meaning "every class". Returns null for player pawns, for roles we cannot read, and
        /// whenever role-based generation is switched off, so behaviour is unchanged there.
        /// </summary>
        private static (string cls, float weight)[] RolePoolFor(Pawn pawn)
        {
            try
            {
                if (pawn == null) return null;
                if (!IsekaiLevelingSettings.enableRoleBasedStats) return null;
                if (pawn.Faction == null || pawn.Faction.IsPlayer) return null;
                if (rng.NextDouble() >= ROLE_FIT_CHANCE) return null;

                return RoleClassPools.TryGetValue(PawnRoleStats.DetectRole(pawn), out var pool) ? pool : null;
            }
            catch
            {
                return null;
            }
        }

        private static string PickClass(string exclude, IsekaiStatAllocation stats, (string cls, float weight)[] pool = null)
        {
            // A pool that excludes everything (single-entry pool already taken as primary)
            // falls back to the full list rather than returning nothing.
            string[] source = ImplementedClasses;
            Dictionary<string, float> roleWeights = null;
            if (pool != null && pool.Length > 0)
            {
                var filtered = pool.Where(e => e.cls != exclude).ToArray();
                if (filtered.Length > 0)
                {
                    source = pool.Select(e => e.cls).ToArray();
                    roleWeights = pool.ToDictionary(e => e.cls, e => e.weight);
                }
            }

            var candidates = exclude == null
                ? source
                : source.Where(c => c != exclude).ToArray();

            if (candidates.Length == 0) return ImplementedClasses[0];

            // Uniform random fallback when no stats provided
            if (stats == null)
                return candidates[rng.Next(candidates.Length)];

            // Build weighted list
            int baseWeight = 10;
            int baseStat = IsekaiStatAllocation.BASE_STAT_VALUE;

            var weights = new float[candidates.Length];
            float totalWeight = 0f;

            for (int i = 0; i < candidates.Length; i++)
            {
                float w = baseWeight;
                if (ClassStatAffinity.TryGetValue(candidates[i], out var affinity))
                {
                    int primaryVal  = stats.GetStat(affinity.primary);
                    int secondaryVal= stats.GetStat(affinity.secondary);
                    w += Math.Max(0, primaryVal  - baseStat) * 3f;
                    w += Math.Max(0, secondaryVal - baseStat) * 1f;
                }
                // Role centrality on top of stat affinity. Without this the pick collapses to
                // "whoever shares the primary stat", which cannot tell an archer from a
                // finesse swordsman since both live on DEX.
                if (roleWeights != null && roleWeights.TryGetValue(candidates[i], out float rw))
                    w *= rw;

                weights[i] = w;
                totalWeight += w;
            }

            // Weighted random pick
            double roll = rng.NextDouble() * totalWeight;
            float cumulative = 0f;
            for (int i = 0; i < candidates.Length; i++)
            {
                cumulative += weights[i];
                if (roll < cumulative)
                    return candidates[i];
            }

            // Fallback (floating-point rounding safety)
            return candidates[candidates.Length - 1];
        }

        /// <summary>
        /// Finds the PassiveTreeDef for a given class name.
        /// </summary>
        // Internal rather than private so the Character Forge can place authored
        // constellations through the same spender NPC auto-assignment uses.
        internal static PassiveTreeDef FindTree(string treeClass)
        {
            return DefDatabase<PassiveTreeDef>.AllDefs
                .FirstOrDefault(t => t.treeClass == treeClass);
        }

        /// <summary>
        /// Spends points by walking the tree outward from the Start node via BFS.
        /// Unlocks nodes in a natural breadth-first pattern, respecting node costs
        /// and <c>requireAllConnected</c> gates. Randomizes neighbor order each wave
        /// so different NPCs get varied builds.
        /// </summary>
        internal static void SpendPointsOnTree(PassiveTreeTracker tracker, PassiveTreeDef tree, int budget)
        {
            if (tree?.nodes == null || tree.nodes.Count == 0) return;

            // ── 1. Unlock the Start node ──
            var startNode = tree.GetStartNode();
            if (startNode == null) return;

            if (!tracker.IsUnlocked(startNode.nodeId))
            {
                int startCost = startNode.cost;
                if (budget < startCost) return;

                ForceUnlock(tracker, startNode.nodeId);
                budget -= startCost;
            }

            if (budget <= 0) return;

            // ── 2. BFS wave expansion ──
            // We keep expanding until we run out of budget or unlockable nodes.
            // Each iteration, we collect all nodes adjacent to at least one unlocked node,
            // shuffle them (for variety), then try to unlock them one by one.
            int maxIterations = tree.nodes.Count + 10; // Safety cap
            for (int iter = 0; iter < maxIterations && budget > 0; iter++)
            {
                var frontier = BuildFrontier(tracker, tree);
                if (frontier.Count == 0) break;

                // Shuffle for variety
                Shuffle(frontier);

                bool unlockedAny = false;
                foreach (var node in frontier)
                {
                    if (budget < node.cost) continue;
                    if (!CanUnlockForAutoAssign(tracker, tree, node)) continue;

                    ForceUnlock(tracker, node.nodeId);
                    budget -= node.cost;
                    unlockedAny = true;

                    // After unlocking, the frontier may have changed —
                    // break and rebuild on next iteration for accuracy.
                    break;
                }

                // If we couldn't unlock anything this pass, we're stuck
                if (!unlockedAny) break;
            }
        }

        /// <summary>
        /// Build the set of candidate nodes: not yet unlocked, adjacent to at least
        /// one unlocked node (or all neighbors for requireAllConnected nodes).
        /// </summary>
        private static List<PassiveNodeRecord> BuildFrontier(PassiveTreeTracker tracker, PassiveTreeDef tree)
        {
            var frontier = new List<PassiveNodeRecord>();

            foreach (var node in tree.nodes)
            {
                if (tracker.IsUnlocked(node.nodeId)) continue;
                if (node.nodeType == PassiveNodeType.Start) continue; // Don't re-unlock start

                var neighbors = tree.GetNeighbors(node.nodeId);
                if (neighbors.Count == 0) continue;

                if (node.requireAllConnected)
                {
                    // All neighbors must be unlocked
                    bool allUnlocked = true;
                    foreach (var nid in neighbors)
                    {
                        if (!tracker.IsUnlocked(nid)) { allUnlocked = false; break; }
                    }
                    if (allUnlocked) frontier.Add(node);
                }
                else
                {
                    // At least one neighbor must be unlocked
                    foreach (var nid in neighbors)
                    {
                        if (tracker.IsUnlocked(nid))
                        {
                            frontier.Add(node);
                            break;
                        }
                    }
                }
            }

            return frontier;
        }

        /// <summary>
        /// Checks unlock eligibility for auto-assign (ignores point cost and pawn/fragment requirements).
        /// Only checks adjacency rules.
        /// </summary>
        private static bool CanUnlockForAutoAssign(PassiveTreeTracker tracker, PassiveTreeDef tree, PassiveNodeRecord node)
        {
            if (tracker.IsUnlocked(node.nodeId)) return false;
            var neighbors = tree.GetNeighbors(node.nodeId);

            if (node.requireAllConnected)
            {
                foreach (var nid in neighbors)
                    if (!tracker.IsUnlocked(nid)) return false;
                return true;
            }

            foreach (var nid in neighbors)
                if (tracker.IsUnlocked(nid)) return true;

            return false;
        }

        /// <summary>
        /// Force-unlocks a node without checking points or fragment requirements.
        /// Used by the auto-assigner since it manages its own budget.
        /// </summary>
        private static void ForceUnlock(PassiveTreeTracker tracker, string nodeId)
        {
            tracker.ForceUnlockNode(nodeId);
        }

        /// <summary>
        /// Fisher-Yates shuffle for variety in NPC builds.
        /// </summary>
        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
