using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using IsekaiLeveling.MobRanking;

namespace IsekaiLeveling
{
    /// <summary>
    /// Owns the two things that are special about Nation rank, the top of the ladder.
    ///
    /// 1. NOBODY is born into it. Nation never appears in the rank roll (see
    ///    PawnStatGenerator.RankProbabilities, and the deliberate SSS clamp in
    ///    RollRankWithBoost). A pawn reaches it exactly two ways: by levelling to
    ///    NATION_MIN_LEVEL, or by being the one story figure who starts there — the
    ///    Empire's faction leader, when Royalty is active and an Empire exists.
    ///
    /// 2. The ladder now has a real ceiling at NATION_MAX_LEVEL. Saves made before that
    ///    cap existed can hold absurd pawns (a naturally rolled SSS used to draw a random
    ///    level anywhere in 401..9999, which is how a level 5907 settlement defender
    ///    happened). Those are pulled back down on load.
    /// </summary>
    public static class NationRankSystem
    {
        /// <summary>
        /// Brings any pawn above the level cap back down to it, then rebuilds the stats and
        /// rank trait to match. Returns true if the pawn was actually changed.
        /// </summary>
        public static bool ClampToLevelCap(Pawn pawn, IsekaiComponent comp)
        {
            if (pawn == null || comp == null || comp.stats == null) return false;

            int cap = IsekaiMod.Settings?.MaxLevel ?? MobRankUtility.NATION_MAX_LEVEL;
            if (comp.currentLevel <= cap) return false;
            if (comp.forgeLocked) return false; // authored characters keep their authored level

            if (pawn.Faction != null && pawn.Faction.IsPlayer)
            {
                // The player's own pawn keeps the build the player made, scaled to the
                // new level. Regenerating it (below) is right for an NPC and wrong here:
                // lowering Max Level replaced a hand-built colonist's stats with a random
                // spread for a random level inside the rank, and threw away the unspent
                // points, on the next load and without a word.
                ScaleBuildToLevel(comp, cap);
            }
            else
            {
                // Rebuild stats for the capped level so the pawn's power matches its new level
                // instead of keeping the stat block of a level 5907 monster.
                string rank = MobRankUtility.RankStringFromLevel(cap);
                PawnStatGenerator.GenerateStatsForRank(rank, comp.stats, pawn);
                comp.stats.availableStatPoints = 0;
            }
            comp.currentLevel = cap;
            comp.InvalidateStatCache();
            PawnStatGenerator.UpdateRankTraitFromStats(pawn, comp);
            return true;
        }

        /// <summary>
        /// Shrinks a pawn's own stat allocation to what a lower level carries: every stat
        /// keeps the same share of the points above the base value, and so do the points
        /// not yet spent. Rounded down, so the result never exceeds the new level's budget.
        /// </summary>
        private static void ScaleBuildToLevel(IsekaiComponent comp, int newLevel)
        {
            int oldLevel = comp.currentLevel;
            if (oldLevel <= 1 || newLevel >= oldLevel) return;
            float keep = Mathf.Clamp01((newLevel - 1f) / (oldLevel - 1f));

            for (int s = 0; s < 6; s++)
            {
                var stat = (IsekaiStatType)s;
                int above = comp.stats.GetStat(stat) - IsekaiStatAllocation.BASE_STAT_VALUE;
                if (above > 0)
                    comp.stats.SetStat(stat, IsekaiStatAllocation.BASE_STAT_VALUE + Mathf.FloorToInt(above * keep));
            }
            comp.stats.availableStatPoints = Mathf.FloorToInt(Mathf.Max(0, comp.stats.availableStatPoints) * keep);
        }

        /// <summary>
        /// Makes the Empire's faction leader Nation rank. Idempotent, so it is safe to run on
        /// every load: a leader already at or above the threshold is left alone.
        /// Does nothing when there is no Empire (Royalty absent, or the faction never spawned).
        /// </summary>
        public static bool TryPromoteEmpireLeader()
        {
            try
            {
                if (Find.FactionManager == null) return false;

                Faction empire = null;
                foreach (Faction f in Find.FactionManager.AllFactionsListForReading)
                {
                    if (f?.def == null) continue;
                    if (f.def.defName == "Empire") { empire = f; break; }
                }
                if (empire?.leader == null) return false;

                Pawn leader = empire.leader;
                var comp = IsekaiComponent.GetCached(leader);
                if (comp == null) return false;
                if (comp.currentLevel >= MobRankUtility.NATION_MIN_LEVEL) return false; // already there
                if (comp.forgeLocked) return false; // authored leaders are not force-promoted

                int target = MobRankUtility.NATION_MIN_LEVEL;
                int cap = IsekaiMod.Settings?.MaxLevel ?? MobRankUtility.NATION_MAX_LEVEL;
                if (target > cap) target = cap;

                PawnStatGenerator.GenerateStatsForRank(MobRankUtility.RankStringFromLevel(target), comp.stats, leader);
                comp.currentLevel = target;
                comp.stats.availableStatPoints = 0;
                comp.statsInitialized = true;
                comp.InvalidateStatCache();
                PawnStatGenerator.UpdateRankTraitFromStats(leader, comp);

                Log.Message($"[Isekai Leveling] Empire leader {leader.LabelShort} set to Nation rank (level {target}).");
                return true;
            }
            catch (System.Exception e)
            {
                Log.Warning("[Isekai Leveling] Empire leader promotion failed: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// One-time-per-load pass: promote the Empire leader and pull any over-cap pawns down.
        /// Called from Game.FinalizeInit alongside the other cache resets.
        /// </summary>
        public static void RunOnGameLoad()
        {
            try
            {
                TryPromoteEmpireLeader();

                int clamped = 0;
                foreach (Pawn p in AllRelevantPawns())
                {
                    var comp = IsekaiComponent.GetCached(p);
                    if (comp == null) continue;
                    if (ClampToLevelCap(p, comp)) clamped++;
                }
                if (clamped > 0)
                    Log.Message($"[Isekai Leveling] Level cap: pulled {clamped} pawn(s) back down to {IsekaiMod.Settings?.MaxLevel ?? MobRankUtility.NATION_MAX_LEVEL}.");
            }
            catch (System.Exception e)
            {
                Log.Warning("[Isekai Leveling] Nation rank load pass failed: " + e.Message);
            }
        }

        /// <summary>
        /// Every humanlike the game currently knows about: on maps, in caravans, and in the
        /// world pawn pool (which is where faction leaders and un-encountered NPCs live).
        /// </summary>
        private static IEnumerable<Pawn> AllRelevantPawns()
        {
            if (Find.Maps != null)
            {
                foreach (Map m in Find.Maps)
                {
                    var list = m?.mapPawns?.AllPawnsSpawned;
                    if (list == null) continue;
                    for (int i = 0; i < list.Count; i++)
                        if (list[i] != null && list[i].RaceProps.Humanlike) yield return list[i];
                }
            }

            var world = Find.WorldPawns?.AllPawnsAliveOrDead;
            if (world != null)
            {
                for (int i = 0; i < world.Count; i++)
                    if (world[i] != null && world[i].RaceProps.Humanlike) yield return world[i];
            }
        }
    }
}
