using HarmonyLib;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    public class VoidMod : Mod
    {
        public const int VoidEnlistPassword = -82541464;
        public static Harmony harmony;
        public static VoidSettings settings;
        public static ModContentPack modPack;

        public VoidMod(ModContentPack pack) : base(pack)
        {
            modPack = pack;
            settings = GetSettings<VoidSettings>();
            harmony = new Harmony("Void.Mod");
            harmony.PatchAll();
            AgingPatches.Apply(harmony);
            Dialog_FormCaravan_AllSendablePawns_Patch.Apply(harmony);
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            base.DoSettingsWindowContents(inRect);
            settings.DoSettingsWindowContents(inRect);
        }

        public override string SettingsCategory()
        {
            return "[RH] Faction: VOID";
        }
    }
}
