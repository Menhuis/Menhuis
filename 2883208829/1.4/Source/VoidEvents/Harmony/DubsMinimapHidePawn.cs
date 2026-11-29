using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Verse;

namespace VoidEvents
{
    [StaticConstructorOnStartup]
    public static class DubsMinimapHidePawn
    {
        static DubsMinimapHidePawn()
        {
            if (Prepare())
            {
                VoidMod.harmony.Patch(method, transpiler:
                    new HarmonyMethod(AccessTools.Method(typeof(DubsMinimapHidePawn), nameof(Transpiler))));
            }
        }
        public static MethodBase method;
        public static bool Prepare()
        {
            method = AccessTools.Method("DubsMintMinimap.MainTabWindow_MiniMap:DrawAllPawns");
            return method != null;
        }
        public static MethodBase TargetMethod()
        {
            return method;
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codeInstructions)
        {
            var codes = codeInstructions.ToList();
            var getterInfo = AccessTools.PropertyGetter(typeof(MapPawns), nameof(MapPawns.AllPawnsSpawned));
            foreach (var code in codes)
            {
                yield return code;
                if (code.Calls(getterInfo))
                {
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DubsMinimapHidePawn),
                        nameof(FilteredList)));
                }
            }
        }

        public static List<Pawn> FilteredList(List<Pawn> pawns)
        {
            return pawns.Where(x => x.kindDef != VoidDefOf.RH_DF2_Stalker).ToList();
        }
    }
}