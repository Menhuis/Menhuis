using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// Saint-and-above BODY titles do not catch fire. Flame that touches them goes out.
    ///
    /// WHY. A pawn on fire drops everything and rolls: vanilla's think tree runs
    /// <c>JobGiver_ExtinguishSelf</c>, which yanks them off whatever they were doing to
    /// beat at themselves. On a Sword God that reads as farce, and it is the exact
    /// counterpart of the psycast-coma immunity the mind titles already have: the caster
    /// titles stopped knocking themselves out with their own spells, and the body titles
    /// stop being interrupted by something a body that durable would simply shrug off.
    ///
    /// WHERE THE LINE IS. This patches <c>FireUtility.TryAttachFire</c>, the only vanilla
    /// path that sets a fire on a thing (flame damage, fire spread, incendiary hits and
    /// beams all go through it), and skips it for qualifying pawns. Refusing before any
    /// fire exists, rather than extinguishing later, is what removes the panic as well:
    /// with no fire attached, <c>JobGiver_ExtinguishSelf</c> finds nothing and never
    /// fires, so the pawn simply keeps working. Burn DAMAGE from the flames they walk
    /// through is untouched; this is immunity to BEING ALIGHT, not to heat.
    ///
    /// DO NOT MOVE THIS BACK TO <c>AttachableThing.AttachTo</c>. That is where it used to
    /// live, and it could not work there. TryAttachFire makes the Fire, calls AttachTo,
    /// then unconditionally calls <c>GenSpawn.Spawn</c> on it. Skipping AttachTo does not
    /// stop the spawn, so the old patch destroyed the fire and vanilla then spawned the
    /// destroyed thing: "Spawning destroyed thing Fire…", "Couldn't add thing Fire… to
    /// spawned things" and "Spawned thing with 0 stackCount", all three at once. It also
    /// let TryAttachFire go on to call <c>pawn.jobs.StopAll()</c> and count a TimesOnFire
    /// record, so the pawn was still interrupted, which was the whole point of the patch.
    ///
    /// WHO QUALIFIES. Tier Saint or higher, and the title's defining stats include STR or
    /// VIT (the body stats), or the balanced Origin line, which carries both. So Sword,
    /// Iron, Titan, Tempest, Rune, Fist, War, Wind, Ward, Oath, Bastion and Origin
    /// qualify; a Magic Saint burns like anyone else, and gets the coma immunity instead.
    ///
    /// Fires attached to ANYTHING else — buildings, plants, unqualified pawns — go through
    /// untouched, and the prefix fails open on any doubt.
    /// </summary>
    [HarmonyPatch(typeof(FireUtility), nameof(FireUtility.TryAttachFire))]
    public static class Patch_TitleFireImmunity
    {
        /// <summary>
        /// Minimum ticks between two "resisted" motes on the same pawn. A pawn standing
        /// in a burning room is offered fire on every fire's complex-calc pass, which
        /// would otherwise stack a column of identical text over their head.
        /// </summary>
        private const int MoteCooldownTicks = 120;

        private static int lastMotePawnId = -1;
        private static int lastMoteTick = -99999;

        [HarmonyPrefix]
        public static bool Prefix(Thing t)
        {
            try
            {
                if (!(t is Pawn pawn) || pawn.Dead) return true;
                if (!IsFireImmuneBody(pawn)) return true;

                // Visible, or "my pawn refuses to burn" reads as a bug rather than a title.
                int now = Find.TickManager.TicksGame;
                if (pawn.Spawned && pawn.Map != null
                    && (pawn.thingIDNumber != lastMotePawnId || now - lastMoteTick >= MoteCooldownTicks))
                {
                    lastMotePawnId = pawn.thingIDNumber;
                    lastMoteTick = now;
                    MoteMaker.ThrowText(pawn.DrawPos, pawn.Map,
                        "Isekai_TitleFireResisted".Translate(), new Color(1f, 0.72f, 0.3f));
                }

                // Skip the whole attach: no Fire is made, spawned, or allowed to stop jobs.
                return false;
            }
            catch
            {
                return true;
            }
        }

        /// <summary>
        /// Saint+ with STR or VIT among the title's defining stats, or Origin. Read off the
        /// trait, so this costs a trait-list walk and no classification — it runs whenever
        /// anything catches fire.
        /// </summary>
        public static bool IsFireImmuneBody(Pawn pawn)
        {
            if (!TitleRead.TryGet(pawn, out string arcId, out TitleTier tier)) return false;
            if (tier < IsekaiBuildTitles.FirstDisciplineTier) return false;

            var arc = IsekaiBuildTitles.ById(arcId);
            if (arc == null) return false;

            // Involves, not primary, so the STR hybrids (Warlord, Warmage) qualify too.
            // VIT names no archetype any more, but it stays in the test: it is the other
            // body stat, and a future archetype built on it should inherit this for free.
            return arc.Involves(IsekaiStatType.Strength)
                || arc.Involves(IsekaiStatType.Vitality);
        }
    }
}
