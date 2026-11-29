using System;
using System.Collections.Generic;
using HarmonyLib;
using IsekaiLeveling;
using IsekaiLeveling.Forge;
using IsekaiLeveling.Quests;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Verifies at startup that the IsekaiLeveling methods this add-on is
    /// compiled against still exist in the loaded base-mod assembly.
    ///
    /// WHY: C# optional parameters are source-compatible but NOT binary
    /// compatible. When the base mod changed
    ///     GenerateStatsForRank(string, IsekaiStatAllocation)
    /// into
    ///     GenerateStatsForRank(string, IsekaiStatAllocation, Pawn = null)
    /// the base mod still compiled fine, but every already-published add-on
    /// build kept emitting a call to the two-argument method that no longer
    /// existed. The result was a MissingMethodException thrown deep inside quest
    /// setup, swallowed by a catch-all, and surfaced to players as "the Guild
    /// duelist could not reach your colony" — which sent several of them
    /// chasing map size and colony placement instead of a version mismatch.
    ///
    /// This probe turns that whole class of failure into one clear log line
    /// naming the exact method that went missing.
    /// </summary>
    public static class GuildCompatCheck
    {
        private static bool _checked;

        /// <summary>True when a required base-mod method could not be resolved.</summary>
        public static bool MismatchDetected { get; private set; }

        public static void RunOnce()
        {
            if (_checked) return;
            _checked = true;

            var missing = new List<string>();

            Probe(missing, typeof(PawnStatGenerator), "AssignRankTrait",
                  typeof(Pawn), typeof(string));
            Probe(missing, typeof(PawnStatGenerator), "CalculateLevelFromStats",
                  typeof(IsekaiStatAllocation));
            Probe(missing, typeof(IsekaiStatAllocation), "GetEffectiveMaxStat");
            Probe(missing, typeof(IsekaiComponent), "GetCached",
                  typeof(Pawn));
            Probe(missing, typeof(IncidentWorker_IsekaiHunt), "CreateHuntQuest",
                  typeof(PawnKindDef), typeof(QuestRank), typeof(float),
                  typeof(float), typeof(Map), typeof(bool));
            // The newest member the roster uses: a main mod older than it leaves
            // the SSS Hero slot empty ("Failed to generate roster slot 0").
            Probe(missing, typeof(ForgeUtility), "FillToMaxCondition",
                  typeof(Thing));

            if (missing.Count == 0) return;

            MismatchDetected = true;
            Log.Error(
                $"{GuildFactionMod.LogPrefix} VERSION MISMATCH with Isekai RPG Leveling.\n" +
                $"These methods the add-on was built against are missing from the loaded base mod:\n" +
                $"  - {string.Join("\n  - ", missing.ToArray())}\n" +
                "Update BOTH mods to their latest versions. Guild quests will fail to start until then.");
        }

        private static void Probe(List<string> missing, Type type, string method, params Type[] args)
        {
            try
            {
                if (AccessTools.Method(type, method, args) == null)
                {
                    string sig = args.Length == 0
                        ? "()"
                        : "(" + string.Join(", ", Array.ConvertAll(args, t => t.Name)) + ")";
                    missing.Add($"{type.Name}.{method}{sig}");
                }
            }
            catch (Exception ex)
            {
                missing.Add($"{type.Name}.{method} (probe failed: {ex.GetType().Name})");
            }
        }

        /// <summary>
        /// True when an exception is the signature of an add-on/base-mod version
        /// mismatch rather than a genuine gameplay failure.
        /// </summary>
        public static bool IsVersionMismatch(Exception ex)
        {
            while (ex != null)
            {
                if (ex is MissingMethodException
                    || ex is MissingFieldException
                    || ex is TypeLoadException) return true;
                ex = ex.InnerException;
            }
            return false;
        }
    }
}
