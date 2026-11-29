using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace IsekaiLeveling.Quests
{
    /// <summary>
    /// Opt-in reward delivery. If the player has built an Isekai_GuildDropZone,
    /// quest rewards are pod-dropped onto it instead of being left where the
    /// contract was finished.
    ///
    /// Why opt-in: world hunts complete on a quest-site map, so rewards used to
    /// land there and had to be caravanned home. Rather than change that for
    /// everyone, the building itself is the switch — no drop zone means the old
    /// behaviour, untouched, on every existing save.
    /// </summary>
    public static class GuildDropZoneUtility
    {
        public const string DropZoneDefName = "Isekai_GuildDropZone";

        /// <summary>
        /// Find a drop zone on a player home map. Prefers the map the player is
        /// currently looking at, so a colony with several zones delivers
        /// somewhere predictable rather than at random.
        /// </summary>
        public static bool TryFindDropZone(out Map map, out IntVec3 cell)
        {
            map = null;
            cell = IntVec3.Invalid;

            var def = DefDatabase<ThingDef>.GetNamedSilentFail(DropZoneDefName);
            if (def == null) return false;

            var maps = Find.Maps;
            if (maps == null) return false;

            Map preferred = Find.CurrentMap;
            Thing found = FindOn(preferred, def);
            if (found != null)
            {
                map = preferred;
                cell = found.Position;
                return true;
            }

            for (int i = 0; i < maps.Count; i++)
            {
                var m = maps[i];
                if (m == null || !m.IsPlayerHome) continue;
                found = FindOn(m, def);
                if (found == null) continue;
                map = m;
                cell = found.Position;
                return true;
            }
            return false;
        }

        private static Thing FindOn(Map map, ThingDef def)
        {
            if (map == null || !map.IsPlayerHome) return null;
            var list = map.listerThings?.ThingsOfDef(def);
            if (list == null || list.Count == 0) return null;
            return list[0];
        }

        /// <summary>
        /// Deliver the given things to a drop zone by pod. Returns false when no
        /// drop zone exists, in which case the caller keeps its existing
        /// placement behaviour.
        /// </summary>
        public static bool TryDeliver(List<Thing> things, string rewardLabel = null)
        {
            if (things == null || things.Count == 0) return false;
            if (!TryFindDropZone(out Map map, out IntVec3 cell)) return false;

            try
            {
                DropPodUtility.DropThingsNear(cell, map, things, 110, false, false, false);

                Announce(rewardLabel ?? "Isekai_GuildDropZone_GenericReward".Translate().ToString(), cell, map);

                Log.Message($"[Isekai] Delivered {things.Count} reward stack(s) to the guild drop zone at {cell}.");
                return true;
            }
            catch (Exception ex)
            {
                // Never let a delivery failure eat the reward — fall back to the
                // caller's normal placement.
                Log.Warning($"[Isekai] Guild drop zone delivery failed: {ex.Message}. Falling back to on-site placement.");
                return false;
            }
        }

        // The letter of the delivery made this tick, and what it lists so far.
        private static ChoiceLetter lastLetter;
        private static int lastLetterTick = -1;
        private static readonly List<string> lastLabels = new List<string>();

        /// <summary>
        /// One "Guild Delivery Arrived" letter per tick, however many deliveries land in it.
        ///
        /// A quest pays its silver and its loot as two deliveries (two payout steps, so one
        /// failing cannot take the other with it), and each used to send its own letter: two
        /// identical blue letters for one quest. A delivery that follows another in the same
        /// tick is now added to the first one's letter instead.
        /// </summary>
        private static void Announce(string rewardLabel, IntVec3 cell, Map map)
        {
            LetterStack stack = Find.LetterStack;
            if (stack == null) return;

            int now = Find.TickManager?.TicksGame ?? -1;
            if (lastLetter != null && now == lastLetterTick && stack.LettersListForReading.Contains(lastLetter))
            {
                lastLabels.Add(rewardLabel);
                lastLetter.Text = "Isekai_GuildDropZone_Delivered_Desc".Translate(lastLabels.ToCommaList());
                return;
            }

            lastLabels.Clear();
            lastLabels.Add(rewardLabel);
            lastLetter = LetterMaker.MakeLetter(
                "Isekai_GuildDropZone_Delivered_Title".Translate(),
                "Isekai_GuildDropZone_Delivered_Desc".Translate(rewardLabel),
                LetterDefOf.PositiveEvent,
                new LookTargets(cell, map));
            lastLetterTick = now;
            stack.ReceiveLetter(lastLetter);
        }
    }
}
