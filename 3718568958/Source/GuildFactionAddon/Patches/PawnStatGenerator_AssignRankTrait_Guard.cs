using System;
using HarmonyLib;
using IsekaiLeveling;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Guard postfix on PawnStatGenerator.AssignRankTrait.
    /// If the pawn is a registered Guild roster member whose assigned rank does
    /// not match what any external system just wrote, we immediately overwrite
    /// the trait back to the canonical rank and pin the level.
    ///
    /// This catches EVERY code path that could change a Guild member's rank:
    ///   - PawnGenerator postfix random rank roll
    ///   - PostSpawnSetup re-initialization
    ///   - CompTickRare level-up rank derivation
    ///   - Manual stat allocation / respec
    ///   - Save/load re-derivation
    ///
    /// The guard is a no-op for non-Guild pawns (O(1) null check on the registry).
    /// </summary>
    [HarmonyPatch(typeof(PawnStatGenerator), nameof(PawnStatGenerator.AssignRankTrait))]
    public static class PawnStatGenerator_AssignRankTrait_Guard
    {
        // Prevent recursion when we re-call AssignRankTrait inside the postfix.
        private static bool _suppressed;

        [HarmonyPostfix]
        public static void Postfix(Pawn pawn, string rank)
        {
            if (_suppressed) return;
            if (pawn == null) return;

            try
            {
                // Hands off anything the player owns. These guards exist to stop
                // other systems corrupting Guild NPCs — not to freeze a pawn the
                // player has recruited. A recruited member must stay free to
                // level and rank up normally.
                //
                // This also self-heals a stale rank pin: if a duel quest ended by
                // expiry (rather than through a resolution path) the challenger
                // kept its pin, and every later rank-threshold crossing would
                // drag the now-colonist back into the old duel band, re-rolling
                // their level and stats while leaving the constellation intact.
                if (pawn.Faction != null && pawn.Faction.IsPlayer)
                {
                    GuildPinnedRankRegistry.Get()?.Unpin(pawn);
                    return;
                }

                var registry = GuildRosterWorldComponent.Get();
                var record = registry?.FindRecord(pawn);

                if (record == null)
                {
                    // Not a roster member — but it may still be a rank-pinned
                    // pawn (e.g. the recruitment-duel challenger, which
                    // IsekaiLeveling's raid re-ranker would otherwise rewrite
                    // when its assault Lord is created).
                    GuardPinnedPawn(pawn, rank);
                    return;
                }

                string expected = record.rank.ToRankSuffix();
                if (rank == expected) return; // correct rank was assigned — nothing to fix

                // Wrong rank assigned to a Guild member. Override.
                _suppressed = true;
                try
                {
                    PawnStatGenerator.AssignRankTrait(pawn, expected);
                }
                finally
                {
                    _suppressed = false;
                }

                // Also pin the level to the rank band so future GetRankFromLevel
                // derivations agree with the trait.
                var comp = IsekaiComponent.GetCached(pawn) ?? pawn.GetComp<IsekaiComponent>();
                if (comp != null)
                {
                    // Delegate to ReassertRank which uses the addon's local stat
                    // distributor (matching our narrower per-rank level bands)
                    // and only regenerates when the saved stats are out of band.
                    GuildRosterGenerator.ReassertRank(pawn, record.rank, record.isLeo, record.isGuildMaster);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Rank guard failed for {pawn?.LabelShortCap}: {ex.Message}");
            }
        }

        /// <summary>
        /// Restore the pinned rank on a non-roster pawn whose rank was just
        /// overwritten. Also realigns level and stats, because the raid
        /// re-ranker rewrites those too before touching the trait.
        /// </summary>
        private static void GuardPinnedPawn(Pawn pawn, string assignedRank)
        {
            var pins = GuildPinnedRankRegistry.Get();
            string expected = pins?.GetPinnedRank(pawn);
            if (string.IsNullOrEmpty(expected)) return;
            if (assignedRank == expected) return;

            if (!GuildRankExtensions.TryParseRankSuffix(expected, out var pinnedRank)) return;

            _suppressed = true;
            try
            {
                PawnStatGenerator.AssignRankTrait(pawn, expected);
            }
            finally
            {
                _suppressed = false;
            }

            // Bring level and stats back inside the pinned rank's band.
            GuildRosterGenerator.ReassertRank(pawn, pinnedRank);
        }
    }
}
