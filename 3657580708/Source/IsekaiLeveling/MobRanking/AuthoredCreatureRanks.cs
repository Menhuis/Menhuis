using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace IsekaiLeveling.MobRanking
{
    /// <summary>
    /// Ranks that an add-on AUTHORED for its creatures, which override anything the combat
    /// power ladder would infer.
    ///
    /// WHY THIS IS NEEDED. MobRankCalculator ranks a creature from its combatPower, which is
    /// right for vanilla and for any mod that fills the field honestly. It is NOT right for
    /// IsekaiCreatures, which assigns ranks by design intent rather than by that one number,
    /// and the two disagree in both directions:
    ///
    ///   Archangel      CP 2800  authored Nation  ladder says SSS   (a scripted world boss)
    ///   Whale / Midhir CP 2500+ authored Nation  ladder says SSS
    ///   Goblin King    CP  900  authored S       ladder says SSS
    ///   Wyverns        CP  330  authored A       ladder says SS
    ///
    /// Left to the ladder, the hunt quest would offer a Nation-tier world boss as an SSS
    /// contract and push wyverns two tiers above where the add-on wants them. Reported by a
    /// player as valkyries and archangels turning up in A and S rank quests.
    ///
    /// HOW IT IS READ. The base mod cannot reference the add-on (the dependency runs the
    /// other way), so the table is picked up by reflection, exactly like the VPE and Simple
    /// Sidearms compatibility layers. The dictionary is typed
    /// <c>Dictionary&lt;string, MobRankTier&gt;</c> and MobRankTier is OUR type, so the cast
    /// is exact rather than duck-typed. If the add-on is absent, renamed, or restructured,
    /// the lookup simply yields nothing and every caller falls back to the ladder.
    ///
    /// <see cref="Register"/> is the supported path for any future add-on: call it once at
    /// startup and no reflection is involved at all.
    /// </summary>
    public static class AuthoredCreatureRanks
    {
        /// <summary>Race defName to the rank its author intends. Empty when no add-on supplies one.</summary>
        private static readonly Dictionary<string, MobRankTier> ranks =
            new Dictionary<string, MobRankTier>();

        private static bool scanned;

        /// <summary>
        /// Declare the rank a creature is meant to hold. Add-ons may call this at startup
        /// instead of relying on the reflection scan. Last writer wins.
        /// </summary>
        public static void Register(string raceDefName, MobRankTier tier)
        {
            if (string.IsNullOrEmpty(raceDefName)) return;
            ranks[raceDefName] = tier;
        }

        /// <summary>The authored rank for a race, if any add-on declared one.</summary>
        public static bool TryGet(string raceDefName, out MobRankTier tier)
        {
            tier = MobRankTier.F;
            if (string.IsNullOrEmpty(raceDefName)) return false;
            EnsureScanned();
            return ranks.TryGetValue(raceDefName, out tier);
        }

        public static int Count
        {
            get { EnsureScanned(); return ranks.Count; }
        }

        /// <summary>
        /// One-shot reflection pass over known add-on registries. Never throws: a failure
        /// here must degrade to "no authored ranks", not break quest generation.
        /// </summary>
        private static void EnsureScanned()
        {
            if (scanned) return;
            scanned = true;

            try
            {
                Type type = AccessTools.TypeByName("IsekaiCreatures.IsekaiCreatureRanks");
                if (type == null) return;

                FieldInfo field = type.GetField("ForcedRanks",
                    BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
                if (field == null) return;

                if (!(field.GetValue(null) is Dictionary<string, MobRankTier> table)) return;

                int added = 0;
                foreach (var kv in table)
                {
                    // Register does not overwrite an explicit earlier Register call from the
                    // add-on itself, because that path runs first and is more deliberate.
                    if (!ranks.ContainsKey(kv.Key))
                    {
                        ranks[kv.Key] = kv.Value;
                        added++;
                    }
                }

                if (Prefs.DevMode && added > 0)
                    Log.Message($"[Isekai Leveling] Picked up {added} authored creature ranks from IsekaiCreatures.");
            }
            catch (Exception ex)
            {
                Log.WarningOnce(
                    "[Isekai Leveling] Could not read authored creature ranks; falling back to " +
                    "combat power for every creature. " + ex.Message, 0x15E0A12);
            }
        }
    }
}
