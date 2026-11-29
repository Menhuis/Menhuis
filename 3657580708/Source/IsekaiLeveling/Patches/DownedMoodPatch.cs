using HarmonyLib;
using RimWorld;
using Verse;
using IsekaiLeveling.MobRanking;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// RPG mood reaction to being put on the ground: humiliation when something BENEATH your
    /// rank downs you, and a sobering "outclassed" when something far above you does.
    ///
    /// Downs with no attacker (aura pressure, disease, falling) are ignored — those have their
    /// own thoughts or no one to blame.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_DownedMood
    {
        // MakeDowned is private, so it can't be referenced with nameof — resolve it by
        // reflection and skip the patch entirely if a future version renames it.
        static bool Prepare()
        {
            if (AccessTools.Method(typeof(Pawn_HealthTracker), "MakeDowned") == null)
            {
                Log.Warning("[Isekai] Pawn_HealthTracker.MakeDowned not found — downed mood thoughts disabled.");
                return false;
            }
            return true;
        }

        static System.Reflection.MethodBase TargetMethod()
            => AccessTools.Method(typeof(Pawn_HealthTracker), "MakeDowned");

        [HarmonyPostfix]
        public static void Postfix(DamageInfo? dinfo, Pawn ___pawn)
        {
            try
            {
                Pawn victim = ___pawn;
                if (victim == null || victim.Dead) return;
                if (!victim.RaceProps.Humanlike) return;
                if (victim.needs?.mood == null) return;

                // Need an attacker to compare ranks against.
                if (!dinfo.HasValue) return;
                if (!(dinfo.Value.Instigator is Pawn attacker) || attacker == victim) return;

                var victimComp = IsekaiComponent.GetCached(victim);
                if (victimComp == null) return;

                int victimRank = (int)victimComp.GetRank();
                int attackerRank = GetRankInt(attacker);

                if (attackerRank < victimRank)
                {
                    // Beaten by someone weaker — stings badly.
                    IsekaiMoods.Gain(victim, IsekaiMoods.Humiliated);
                }
                else if (attackerRank - victimRank >= 2)
                {
                    // Crushed by something far beyond you.
                    IsekaiMoods.Gain(victim, IsekaiMoods.Outclassed);
                }
            }
            catch
            {
                // Never let a mood reaction interfere with a pawn going down.
            }
        }

        /// <summary>Rank of any pawn: mob rank if present, else isekai level-rank, else F.</summary>
        private static int GetRankInt(Pawn p)
        {
            var mob = p.GetComp<MobRankComponent>();
            if (mob != null && mob.IsInitialized) return (int)mob.Rank;
            var ic = IsekaiComponent.GetCached(p);
            if (ic != null) return (int)ic.GetRank();
            return (int)MobRankTier.F;
        }
    }
}
