using Verse;

namespace IsekaiLeveling.Abilities
{
    public class HediffCompProperties_AuraPressureStun : HediffCompProperties
    {
        public HediffCompProperties_AuraPressureStun()
        {
            compClass = typeof(HediffComp_AuraPressureStun);
        }
    }

    /// <summary>
    /// Keeps an aura-pressured pawn incapacitated WITHOUT making it Downed.
    ///
    /// Aura Pressure used to apply capMods (Moving 0), which really does down the pawn — and a
    /// downed pawn is a casualty as far as the rest of the game is concerned: raid lords recount
    /// and flee, quest state advances, colonists queue rescue jobs, and the victim can be
    /// captured where it lies. A vanilla STUN produces the same "can't act" result through a
    /// channel the AI already expects (it is what EMP and stun weapons use) and sets none of
    /// those flags.
    ///
    /// AuraFeel stuns for the full cast duration up front, so this comp is the safety net rather
    /// than the primary driver: it re-asserts the stun if something else cut it short (damage
    /// feeds StunHandler.Notify_DamageApplied, and any mod can call StopStun), and it keeps the
    /// stun matched to the hediff if the duration is extended by a second cast.
    /// </summary>
    public class HediffComp_AuraPressureStun : HediffComp
    {
        /// <summary>How often to re-assert the stun. Cheap, and 0.5s of freedom if something
        /// else cancelled the stun is not enough for the pawn to finish a job.</summary>
        private const int RefreshIntervalTicks = 30;

        private int sinceRefresh;

        public HediffCompProperties_AuraPressureStun Props =>
            (HediffCompProperties_AuraPressureStun)props;

        // 1.6 drives hediffs through PostTickInterval with a variable delta — pawns outside the
        // player's attention tick in coarser buckets. Overriding the interval form means the
        // refresh runs no matter which bucket the victim is in; the per-tick CompPostTick is only
        // reached when delta == 1 and would silently stop firing for off-screen pawns.
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            Pawn pawn = parent?.pawn;
            if (pawn == null || pawn.Dead || !pawn.Spawned) return;

            sinceRefresh += delta;
            if (sinceRefresh < RefreshIntervalTicks) return;
            sinceRefresh = 0;

            // Stun exactly as long as the hediff has left, so the two end together instead of the
            // victim standing frozen for a beat after the pressure visibly lifts.
            int remaining = RemainingTicks();
            if (remaining > 0) ApplyStunFor(pawn, remaining);
        }

        /// <summary>Belt-and-braces: if the hediff goes away early (dev tools, a save edit,
        /// another mod) the pawn gets up immediately instead of staying locked with no visible
        /// cause.</summary>
        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            parent?.pawn?.stances?.stunner?.StopStun();
        }

        private int RemainingTicks()
        {
            var disappears = parent?.TryGetComp<HediffComp_Disappears>();
            return disappears?.ticksToDisappear ?? RefreshIntervalTicks * 2;
        }

        /// <summary>
        /// The one place the stun is applied. showMote is explicitly false — it defaults to true,
        /// and this is re-asserted every 30 ticks for the whole duration, so the default would
        /// stack a mote on the victim several times a second on top of the ability's own VFX.
        /// </summary>
        public static void ApplyStunFor(Pawn pawn, int ticks)
        {
            var stunner = pawn?.stances?.stunner;
            if (stunner == null || ticks <= 0) return;
            stunner.StunFor(ticks, null, addBattleLog: false, showMote: false);
        }
    }
}
