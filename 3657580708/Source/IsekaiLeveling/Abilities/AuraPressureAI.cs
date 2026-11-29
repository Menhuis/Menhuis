using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using IsekaiLeveling.MobRanking;

namespace IsekaiLeveling.Abilities
{
    /// <summary>
    /// Lets hostile NPCs use Aura Pressure against the colony.
    ///
    /// Runs a throttled roll rather than hooking the think tree: every CHECK_INTERVAL ticks it
    /// looks for hostile humanlikes of rank S or better that are off cooldown and actually have
    /// weaker victims in reach, then rolls per candidate. The roll is weighted by rank and by
    /// how many victims are in range, so an enemy tends to release it when it will actually
    /// hurt — not into an empty field.
    ///
    /// Perf: one pass over spawned pawns per check, then squared-distance tests per candidate.
    /// (A radial CELL scan would be ~4,500 cells for an SSS caster — far more expensive.)
    /// </summary>
    public class AuraPressureAIComponent : MapComponent
    {
        private const int CHECK_INTERVAL = 250;      // ~4 seconds at normal speed
        private const int MAX_CASTS_PER_CHECK = 1;   // never let a whole warband fire at once

        // Per-check chance by caster rank, before the victim-count weighting.
        private const float CHANCE_S = 0.09f;
        private const float CHANCE_SS = 0.13f;
        private const float CHANCE_SSS = 0.18f;

        private readonly List<Pawn> candidates = new List<Pawn>();

        public AuraPressureAIComponent(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            // Offset by map so multiple maps don't all scan on the same tick.
            if ((Find.TickManager.TicksGame + map.uniqueID) % CHECK_INTERVAL != 0) return;
            if (!IsekaiLevelingSettings.enableNpcAuraPressure) return;

            try
            {
                TryRollCasts();
            }
            catch (System.Exception e)
            {
                Log.WarningOnce($"[Isekai] NPC Aura Pressure check failed: {e.Message}", 0x5A17);
            }
        }

        private void TryRollCasts()
        {
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            if (all == null || all.Count == 0) return;

            candidates.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                if (IsEligibleCaster(all[i])) candidates.Add(all[i]);
            }
            if (candidates.Count == 0) return;

            int casts = 0;
            for (int i = 0; i < candidates.Count && casts < MAX_CASTS_PER_CHECK; i++)
            {
                Pawn caster = candidates[i];
                var comp = IsekaiComponent.GetCached(caster);
                if (comp == null) continue;

                MobRankTier rank = comp.GetRank();
                float range = AuraFeel.RangeFor(rank);
                if (range <= 0f) continue;

                // Only worth releasing if someone weaker is actually inside the radius.
                int victims = CountVictimsInRange(caster, range, (int)rank, all);
                if (victims <= 0) continue;

                // More targets in reach -> more likely to unleash it now.
                float chance = BaseChanceFor(rank) * Mathf.Min(2f, 1f + 0.15f * (victims - 1));
                if (!Rand.Chance(chance)) continue;

                AuraFeel.Activate(caster, comp);
                casts++;
            }
        }

        private bool IsEligibleCaster(Pawn p)
        {
            if (p == null || p.Dead || p.Downed || !p.Spawned) return false;
            // Stunned but not downed is now a real state (Aura Pressure stuns rather than
            // downs), so it has to be excluded explicitly or pressured NPCs cast back.
            if (AuraFeel.IsStunned(p)) return false;
            if (!p.RaceProps.Humanlike) return false;
            if (p.Faction == null || p.Faction.IsPlayer) return false;
            if (!p.HostileTo(Faction.OfPlayer)) return false;
            if (!p.Awake()) return false;

            // Fleeing or broken pawns aren't asserting dominance over anyone.
            if (p.mindState?.mentalStateHandler?.InMentalState == true) return false;

            var comp = IsekaiComponent.GetCached(p);
            if (comp == null) return false;
            if (!AuraFeel.RankAllows(comp)) return false;
            if (AuraFeel.CooldownRemaining(comp) > 0) return false;

            return true;
        }

        /// <summary>
        /// Counts pawns the caster would actually WANT to put down: hostile to the caster,
        /// non-allied, alive, standing, and strictly lower rank. Mirrors the filter in
        /// <see cref="AuraFeel.Activate"/> so the AI never fires a cast that hits nothing —
        /// and the hostility test stops raiders from wasting it on passing wildlife.
        /// </summary>
        private static int CountVictimsInRange(Pawn caster, float range, int casterRank, IReadOnlyList<Pawn> all)
        {
            float rangeSq = range * range;
            IntVec3 origin = caster.Position;
            int count = 0;

            for (int i = 0; i < all.Count; i++)
            {
                Pawn t = all[i];
                if (t == null || t == caster) continue;
                if (t.Dead || t.Downed || !t.Spawned) continue;
                if ((t.Position - origin).LengthHorizontalSquared > rangeSq) continue;
                if (!t.HostileTo(caster)) continue;              // don't burn it on wildlife
                if (AuraFeel.IsAllyOf(caster, t)) continue;
                if (AuraFeel.GetPawnRankInt(t) >= casterRank) continue;
                count++;
            }
            return count;
        }

        private static float BaseChanceFor(MobRankTier rank)
        {
            switch (rank)
            {
                case MobRankTier.Nation:
                case MobRankTier.SSS: return CHANCE_SSS;
                case MobRankTier.SS: return CHANCE_SS;
                default: return CHANCE_S;   // S is the floor — nothing lower is eligible
            }
        }
    }
}
