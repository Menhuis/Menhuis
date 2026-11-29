using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Entry point for the Guild Faction Addon.
    /// Applies Harmony patches individually so a single failure does not abort loading.
    /// </summary>
    public class GuildFactionMod : Mod
    {
        public const string HarmonyId = "JellyCreative.GuildFactionAddon";
        public const string LogPrefix = "[IsekaiGuild]";

        public static GuildFactionMod Instance { get; private set; }

        public GuildFactionMod(ModContentPack content) : base(content)
        {
            Instance = this;

            var harmony = new Harmony(HarmonyId);
            int patched = 0;
            int skipped = 0;
            var assembly = Assembly.GetExecutingAssembly();

            foreach (var type in assembly.GetTypes())
            {
                try
                {
                    var patchMethods = HarmonyMethodExtensions.GetFromType(type);
                    if (patchMethods != null && patchMethods.Any())
                    {
                        harmony.CreateClassProcessor(type).Patch();
                        patched++;
                    }
                }
                catch (Exception ex)
                {
                    skipped++;
                    Log.Warning($"{LogPrefix} Skipped Harmony patch {type.Name}: {ex.Message}");
                }
            }

            if (skipped == 0)
                Log.Message($"{LogPrefix} Guild Faction Addon initialized ({patched} patches applied)");
            else
                Log.Warning($"{LogPrefix} Guild Faction Addon initialized with {skipped} skipped patch(es) ({patched} applied)");
        }
    }
}
