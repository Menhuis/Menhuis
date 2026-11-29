using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// Lifts vanilla's hidden ceiling on mining speed, which silently discarded every
    /// bonus past roughly 6700% and made STR's mining bonus look broken.
    ///
    /// Vanilla does not mine continuously. It swings a pick every
    /// <c>ticksToPickHit = Math.Round(100 / MiningSpeed)</c> ticks for a flat 80 damage
    /// (40 on non-natural rock). That divisor is an INTEGER, so:
    ///
    ///   MiningSpeed  67  ->  1 tick per hit
    ///   MiningSpeed 100  ->  1 tick per hit
    ///   MiningSpeed 400  ->  0, which the tick loop also treats as one hit per tick
    ///
    /// One hit per tick is the hard floor; everything above MiningSpeed ~67 mines at
    /// exactly the same rate. (Lower down the quantisation still bites: 40 and 66 both
    /// round to 2 ticks.)
    ///
    /// That is what produced the player report "STR 900 mines fine, but add INT 900 and
    /// the STR bonus stops working entirely". INT drives WorkSpeedGlobal, which is a
    /// stat factor of MiningSpeed, and at high level that alone clears the ceiling — so
    /// STR's multiplier lands on a value that is already pinned and changes nothing.
    /// Drop INT and the pawn falls back under the ceiling, where STR visibly works
    /// again. Both halves of the report are exactly right.
    ///
    /// The fix converts the speed vanilla cannot spend into damage instead of cadence:
    /// after each real pick hit, deal the surplus as extra Mining damage. Nothing is
    /// reimplemented — the rock is still destroyed by vanilla's own DoDamage on a later
    /// hit, so ore drops, vein flood-fill and the mining-yield accounting are untouched.
    ///
    /// Inert for any pawn under the ceiling, which is every vanilla pawn: a legendary
    /// miner at skill 20 sits near MiningSpeed 2.5.
    ///
    /// See also STAT_CEILING_AUDIT.md — this is the same class of defect as the stat
    /// clamps fixed there, except the ceiling lives in vanilla's job driver rather than
    /// in a StatDef, so no amount of auditing StatDefs would have found it.
    /// </summary>
    [HarmonyPatch(typeof(JobDriver_Mine), "DoDamage")]
    public static class Patch_MiningSpeedCeiling
    {
        // JobDriver_Mine.BaseTicksBetweenPickHits / BaseDamagePerPickHit_*
        private const float BaseTicksBetweenPickHits = 100f;
        private const int DamagePerHit_NaturalRock = 80;
        private const int DamagePerHit_Other = 40;

        static bool Prepare()
        {
            if (AccessTools.Method(typeof(JobDriver_Mine), "DoDamage") == null)
            {
                Log.Warning("[Isekai] JobDriver_Mine.DoDamage not found — mining speed ceiling patch skipped");
                return false;
            }
            return true;
        }

        static void Postfix(Thing target, Pawn actor)
        {
            try
            {
                // Vanilla's hit already landed. If it finished the rock, there is nothing
                // left to top up and DestroyMined has already run.
                if (target == null || actor == null) return;
                if (target.Destroyed || !target.Spawned) return;
                if (!target.def.useHitPoints || target.HitPoints <= 1) return;

                float speed = actor.GetStatValue(StatDefOf.MiningSpeed);
                if (speed <= 0f || float.IsNaN(speed) || float.IsInfinity(speed)) return;

                // Reproduce vanilla's cadence, including the fact that Math.Round can
                // return 0 — the tick loop treats that as one hit per tick, same as 1.
                int ticksPerHit = Math.Max(1, (int)Math.Round(BaseTicksBetweenPickHits / speed));

                // How much faster the pawn should be than the cadence can express.
                float surplus = speed * ticksPerHit / BaseTicksBetweenPickHits - 1f;
                if (surplus <= 0.01f) return;   // the normal case: nothing to do

                int perHit = (target.def.building != null && target.def.building.isNaturalRock)
                    ? DamagePerHit_NaturalRock
                    : DamagePerHit_Other;

                int extra = Mathf.RoundToInt(perHit * surplus);
                if (extra <= 0) return;

                // NEVER destroy it ourselves. Vanilla routes ore drops through
                // Mineable.DestroyMined, which it only reaches by finding HitPoints <=
                // perHit on a later pick hit. Leaving 1 HP hands that job back intact and
                // costs at most one extra tick.
                extra = Math.Min(extra, target.HitPoints - 1);
                if (extra <= 0) return;

                // Mining damage from a Pawn instigator, exactly as vanilla builds it —
                // Mineable.PreApplyDamage picks it up and credits yieldPct, so mining
                // yield stays correct for the surplus too.
                target.TakeDamage(new DamageInfo(DamageDefOf.Mining, extra, 0f, -1f, actor));
            }
            catch (Exception ex)
            {
                Log.WarningOnce($"[Isekai] Mining speed ceiling patch failed: {ex.Message}", 0x1E5E4A01);
            }
        }
    }
}
