using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace IsekaiLeveling.Quests
{
    /// <summary>
    /// Duel focus: while a title duel is being FOUGHT, nobody can break, turn or wipe
    /// either duellist's mind. Weapons, damage psycasts, stuns and downing all still
    /// land. This is still a fight. It just cannot be won by taking the other duellist's
    /// mind instead of beating them.
    ///
    /// WHY. A rival rolled with Vanilla Psycasts Expanded paths opened a duel by casting
    /// Mind Wipe across the field: the champion switched sides with their skills
    /// regenerated from scratch, and a Nation-ranked colonist was simply gone. Berserk
    /// turned a champion on their own colony, and fear walked them off the map, which
    /// the tracker scores as a forfeit. The player could do the same to the rival
    /// (Mind Wipe and the rival walked off as a recruit in legendary kit). Each of these
    /// skips the duel entirely, in both directions.
    ///
    /// THREE DOORS, and every VPE and vanilla route we found goes through one of them:
    ///   1. MentalStateHandler.TryStartMentalState: Berserk, fear/flee, Neuroquake, VPE's
    ///      GiveMentalState (which passes forced: true), plus ordinary mood breaks
    ///      mid-fight.
    ///   2. Pawn.SetFaction: VPE JoinFaction, vanilla recruitment, and the faction half
    ///      of the Harmonist mind control.
    ///   3. VPE's AbilityExtension_MindWipe.Cast: it calls SetFaction and then wipes
    ///      memories, relations, skills and ideoligion regardless, so door 2 alone would
    ///      still gut the champion. It gets its own guard.
    ///   Plus one side door: VPE's mind-control hediff re-lords the pawn around its
    ///   faction change, so it is refused whole (TitleDuelFocusMindControl, below).
    ///
    /// Scope is the two pawns of the duel being fought (TitleDuelTracker.IsFocused) and
    /// nothing else. A pending duel, a concluded one, guild duels and ordinary raids all
    /// keep vanilla and VPE behaviour exactly.
    /// </summary>
    internal static class TitleDuelFocus
    {
        /// <summary>Floating text over a duellist who just shrugged something off.</summary>
        internal static void NotifyResisted(Pawn pawn)
        {
            try
            {
                if (pawn != null && pawn.Spawned && pawn.Map != null)
                    MoteMaker.ThrowText(pawn.DrawPos, pawn.Map,
                        "Isekai_Duel_FocusResisted".Translate(), new UnityEngine.Color(1f, 0.85f, 0.3f));
            }
            catch { /* cosmetic only */ }
        }
    }

    [HarmonyPatch(typeof(MentalStateHandler), nameof(MentalStateHandler.TryStartMentalState))]
    public static class Patch_TitleDuelFocus_MentalState
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn ___pawn, bool causedByDamage, ref bool __result)
        {
            if (!TitleDuelTracker.IsFocused(___pawn)) return true;
            __result = false;
            // No floating text for damage-caused attempts: vanilla retries its
            // low-health PanicFlee on every hit a wounded non-player pawn takes, which
            // would paint "resisted" over each blow for the rest of the fight. (It also
            // means a rival no longer bolts at low health. A duel ends on the field.)
            if (!causedByDamage) TitleDuelFocus.NotifyResisted(___pawn);
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction))]
    public static class Patch_TitleDuelFocus_SetFaction
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn __instance, Faction newFaction)
        {
            // Same-faction calls are vanilla's own no-op path; nothing to guard.
            if (newFaction == __instance.Faction) return true;
            if (!TitleDuelTracker.IsFocused(__instance)) return true;
            TitleDuelFocus.NotifyResisted(__instance);
            return false;
        }
    }

    /// <summary>
    /// Drops focused duellists from a Mind Wipe's targets before VPE runs it; the cast is
    /// skipped outright when nobody is left. Only patched when VPE is loaded.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_TitleDuelFocus_VPEMindWipe
    {
        private const string MindWipeType = "VanillaPsycastsExpanded.AbilityExtension_MindWipe";

        static bool Prepare()
        {
            if (!Compatibility.ModCompatibility.VanillaPsycastsExpandedActive) return false;
            Type type = AccessTools.TypeByName(MindWipeType);
            return type != null && AccessTools.Method(type, "Cast") != null;
        }

        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName(MindWipeType), "Cast");

        [HarmonyPrefix]
        public static bool Prefix(ref GlobalTargetInfo[] targets)
        {
            try
            {
                if (targets == null || targets.Length == 0) return true;

                List<GlobalTargetInfo> kept = null;
                for (int i = 0; i < targets.Length; i++)
                {
                    if (!(targets[i].Thing is Pawn pawn) || !TitleDuelTracker.IsFocused(pawn)) continue;
                    if (kept == null) kept = new List<GlobalTargetInfo>(targets);
                    kept.Remove(targets[i]);
                    TitleDuelFocus.NotifyResisted(pawn);
                }

                if (kept == null) return true;          // no duellist targeted: VPE as usual
                if (kept.Count == 0) return false;      // only duellists: the wipe fizzles
                targets = kept.ToArray();
                return true;
            }
            catch
            {
                return true;   // any doubt: let VPE do what VPE does
            }
        }
    }

    /// <summary>
    /// VPE's Harmonist mind control never takes hold on a focused duellist.
    ///
    /// Refusing the faction change (above) is not enough for this one. The hediff's
    /// comp pulls the pawn out of its lord BEFORE it asks for the new faction, and when
    /// the hediff expires it builds a defend-point lord and adds the pawn to it. With
    /// only SetFaction refused, the rival dropped out of its no-flee assault lord for
    /// the duration and could end up in two lords at once ("Pawns can't be members of
    /// more than one lord"). So the hediff is taken straight back off, and its
    /// removal callback is skipped for that one removal: it would otherwise run the
    /// restore half of a control that never began, with a null old faction.
    /// Two classes because Harmony applies every patch method in a class to every
    /// target the class names.
    /// </summary>
    internal static class TitleDuelFocusMindControl
    {
        internal const string CompType = "VanillaPsycastsExpanded.Harmonist.HediffComp_MindControl";

        /// <summary>The comp whose hediff is being taken back off right now, if any.</summary>
        internal static HediffComp removing;

        internal static bool Available(string method)
        {
            if (!Compatibility.ModCompatibility.VanillaPsycastsExpandedActive) return false;
            Type type = AccessTools.TypeByName(CompType);
            return type != null && AccessTools.Method(type, method) != null;
        }
    }

    [HarmonyPatch]
    public static class Patch_TitleDuelFocus_VPEMindControlAdd
    {
        static bool Prepare() => TitleDuelFocusMindControl.Available("CompPostPostAdd");

        static MethodBase TargetMethod() =>
            AccessTools.Method(AccessTools.TypeByName(TitleDuelFocusMindControl.CompType), "CompPostPostAdd");

        [HarmonyPrefix]
        public static bool Prefix(HediffComp __instance)
        {
            try
            {
                Pawn pawn = __instance?.Pawn;
                if (!TitleDuelTracker.IsFocused(pawn)) return true;

                TitleDuelFocus.NotifyResisted(pawn);
                TitleDuelFocusMindControl.removing = __instance;
                try { pawn.health.RemoveHediff(__instance.parent); }
                finally { TitleDuelFocusMindControl.removing = null; }
                return false;
            }
            catch
            {
                return true;   // any doubt: let VPE do what VPE does
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_TitleDuelFocus_VPEMindControlRemoved
    {
        static bool Prepare() => TitleDuelFocusMindControl.Available("CompPostPostRemoved");

        static MethodBase TargetMethod() =>
            AccessTools.Method(AccessTools.TypeByName(TitleDuelFocusMindControl.CompType), "CompPostPostRemoved");

        [HarmonyPrefix]
        public static bool Prefix(HediffComp __instance) =>
            !ReferenceEquals(__instance, TitleDuelFocusMindControl.removing);
    }
}
