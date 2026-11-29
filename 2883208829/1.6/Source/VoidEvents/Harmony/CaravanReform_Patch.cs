using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace VoidEvents
{
    /// <summary>
    /// Safety net for re-forming a caravan on a map the colonists are standing on (after a V.O.I.D. base or laboratory
    /// has fallen). The game builds the list of people who can leave from the pawns on the map and quietly skips any
    /// pawn that is in a group (a "lord") that cannot be sent away, or that is flagged as a quest guest or helper.
    /// If that skips every colonist the dialog is blank: nobody can leave, and when the map is removed they are lost.
    ///
    /// So when re-forming and the game lists no colonist at all although free colonists are on the map, they are put back
    /// in the list, and the reason the game skipped them is written to the log. Re-forming is immediate (the pawns simply
    /// walk off the map), so nothing has to be gathered first. A list that already holds at least one colonist is never
    /// touched, and neither is forming a caravan from a home map.
    ///
    /// It is applied by hand from <see cref="VoidMod"/> and not through the attribute scan, so that if a game version
    /// changes this method the safety net is skipped with a log line instead of stopping the rest of the mod's patches.
    /// </summary>
    public static class Dialog_FormCaravan_AllSendablePawns_Patch
    {
        public static void Apply(Harmony harmony)
        {
            try
            {
                var target = AccessTools.Method(typeof(Dialog_FormCaravan), "AllSendablePawns", new[] { typeof(Map), typeof(bool) });
                if (target == null || target.ReturnType != typeof(List<Pawn>))
                {
                    Log.Warning("[V.O.I.D.] Dialog_FormCaravan.AllSendablePawns(Map, bool) was not found; the re-form caravan safety net is off.");
                    return;
                }
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(Dialog_FormCaravan_AllSendablePawns_Patch), nameof(Postfix)));
            }
            catch (Exception ex)
            {
                Log.Warning("[V.O.I.D.] The re-form caravan safety net could not be applied and is off: " + ex.Message);
            }
        }

        public static void Postfix(ref List<Pawn> __result, object[] __args)
        {
            Map map = __args != null && __args.Length > 1 ? __args[0] as Map : null;
            bool reform = __args != null && __args.Length > 1 && __args[1] is bool b && b;
            if (!reform || map == null || __result == null)
            {
                return;
            }
            for (int i = 0; i < __result.Count; i++)
            {
                if (__result[i].IsFreeColonist)
                {
                    return;
                }
            }

            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            if (colonists.Count == 0)
            {
                return;
            }

            var reasons = new Dictionary<string, int>();
            int rescued = 0;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                if (!pawn.RaceProps.allowedOnCaravan || __result.Contains(pawn))
                {
                    continue;
                }
                __result.Add(pawn);
                rescued++;
                string reason = WhySkipped(pawn);
                reasons.TryGetValue(reason, out int count);
                reasons[reason] = count + 1;
            }
            if (rescued == 0)
            {
                return;
            }

            var summary = new StringBuilder();
            foreach (var entry in reasons)
            {
                if (summary.Length > 0)
                {
                    summary.Append(", ");
                }
                summary.Append(entry.Key).Append(" x").Append(entry.Value);
            }
            Log.Warning("[V.O.I.D.] The re-form caravan list for " + (map.Parent?.LabelCap.ToString() ?? "this map") +
                " was empty although " + colonists.Count + " colonists are on it. The game skipped them (" + summary +
                "); they were put back in the list so the caravan can still be formed.");
        }

        /// <summary>Which of the game's rules left this colonist out of the list.</summary>
        private static string WhySkipped(Pawn pawn)
        {
            if (QuestUtility.IsQuestHelper(pawn))
            {
                return "quest helper";
            }
            if (QuestUtility.IsQuestLodger(pawn))
            {
                return "quest guest";
            }
            Lord lord = pawn.GetLord();
            if (lord != null && lord.LordJob != null && !lord.LordJob.IsCaravanSendable)
            {
                return "in group " + lord.LordJob.GetType().Name;
            }
            return "other";
        }
    }
}
