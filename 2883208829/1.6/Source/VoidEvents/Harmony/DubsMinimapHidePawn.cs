using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace VoidEvents
{
    /// <summary>Keeps Stalkers off the Dubs Mint Minimap (optional integration).</summary>
    [StaticConstructorOnStartup]
    public static class DubsMinimapHidePawn
    {
        private static readonly List<Pawn> filtered = new List<Pawn>();

        static DubsMinimapHidePawn()
        {
            var method = AccessTools.Method("DubsMintMinimap.MainTabWindow_MiniMap:DrawAllPawns");
            if (method != null)
            {
                VoidMod.harmony.Patch(method, transpiler: new HarmonyMethod(typeof(DubsMinimapHidePawn), nameof(Transpiler)));
            }
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codeInstructions)
        {
            var getter = AccessTools.PropertyGetter(typeof(MapPawns), nameof(MapPawns.AllPawnsSpawned));
            var filter = AccessTools.Method(typeof(DubsMinimapHidePawn), nameof(FilteredList));
            foreach (var code in codeInstructions)
            {
                yield return code;
                if (code.Calls(getter))
                {
                    yield return new CodeInstruction(OpCodes.Call, filter);
                }
            }
        }

        public static List<Pawn> FilteredList(List<Pawn> pawns)
        {
            filtered.Clear();
            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i].kindDef != VoidDefOf.RH_DF2_Stalker)
                {
                    filtered.Add(pawns[i]);
                }
            }
            return filtered;
        }
    }
}
