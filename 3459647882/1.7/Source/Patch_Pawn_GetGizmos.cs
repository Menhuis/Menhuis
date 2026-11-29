using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AutoCastSpecialistCommands
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    [StaticConstructorOnStartup]
    public static class Patch_Pawn_GetGizmos
    {
        public static readonly Texture2D AutoCastTex = ContentFinder<Texture2D>.Get("UI/CheckAuto", false) ?? ContentFinder<Texture2D>.Get("UI/CheckAutoFallback");

        [HarmonyPatch(typeof(Command), "GizmoOnGUIInt")]
        [HarmonyPrefix]
        public static bool GizmoOnGUIPrefix(Command __instance, Rect butRect, GizmoRenderParms parms, ref GizmoResult __result)
        {
            if (__instance is Command_Ability cmd && Mouse.IsOver(butRect) && Event.current != null && Event.current.button == 1 && Event.current.type == EventType.MouseDown)
            {
                AbilityDef def = cmd.Ability?.def;
                bool handled = false;

                if (def == AutoCastDefs.FarmingCommandDef)
                {
                    AutoCastSpecialistCommands.settings.enableAutoCastFarmingCommand = !AutoCastSpecialistCommands.settings.enableAutoCastFarmingCommand;
                    handled = true;
                }
                else if (def == AutoCastDefs.MiningCommandDef)
                {
                    AutoCastSpecialistCommands.settings.enableAutoCastMiningCommand = !AutoCastSpecialistCommands.settings.enableAutoCastMiningCommand;
                    handled = true;
                }
                else if (def == AutoCastDefs.ProductionCommandDef)
                {
                    AutoCastSpecialistCommands.settings.enableAutoCastProductionCommand = !AutoCastSpecialistCommands.settings.enableAutoCastProductionCommand;
                    handled = true;
                }
                else if (def == AutoCastDefs.ResearchCommandDef)
                {
                    AutoCastSpecialistCommands.settings.enableAutoCastResearchCommand = !AutoCastSpecialistCommands.settings.enableAutoCastResearchCommand;
                    handled = true;
                }
                else if (def == AutoCastDefs.CookingCommandDef)
                {
                    AutoCastSpecialistCommands.settings.enableAutoCastCookingCommand = !AutoCastSpecialistCommands.settings.enableAutoCastCookingCommand;
                    handled = true;
                }
                else if (def == AutoCastDefs.VoidCommandDef)
                {
                    AutoCastSpecialistCommands.settings.enableAutoCastVoidCommand = !AutoCastSpecialistCommands.settings.enableAutoCastVoidCommand;
                    handled = true;
                }
                else if (def == AutoCastDefs.MajordomoWorkCommandDef)
                {
                    AutoCastSpecialistCommands.settings.enableAutoCastMajordomoWorkCommand = !AutoCastSpecialistCommands.settings.enableAutoCastMajordomoWorkCommand;
                    handled = true;
                }

                if (handled)
                {
                    SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                    //                    Event.current.Use();
                    __result = new GizmoResult(GizmoState.Clear);
                    return false;
                }
            }

            return true;
        }

        [HarmonyPatch(typeof(Command), "GizmoOnGUIInt")]
        [HarmonyPostfix]
        public static void GizmoOnGUIPostfix(Command __instance, GizmoResult __result, Rect butRect, GizmoRenderParms parms)
        {
            if (__instance.GetType() == typeof(Command_Ability))
            {
                var cmd = __instance as Command_Ability;

                // Farming
                if (cmd.Ability.def == AutoCastDefs.FarmingCommandDef)
                {
                    if (AutoCastSpecialistCommands.settings.enableAutoCastFarmingCommand)
                    {
                        DrawAutoCastIcon(butRect, parms);
                    }
                }

                // Mining
                if (cmd.Ability.def == AutoCastDefs.MiningCommandDef)
                {
                    if (AutoCastSpecialistCommands.settings.enableAutoCastMiningCommand)
                    {
                        DrawAutoCastIcon(butRect, parms);
                    }
                }

                // Production
                if (cmd.Ability.def == AutoCastDefs.ProductionCommandDef)
                {
                    if (AutoCastSpecialistCommands.settings.enableAutoCastProductionCommand)
                    {
                        DrawAutoCastIcon(butRect, parms);
                    }
                }

                // Research
                if (cmd.Ability.def == AutoCastDefs.ResearchCommandDef)
                {
                    if (AutoCastSpecialistCommands.settings.enableAutoCastResearchCommand)
                    {
                        DrawAutoCastIcon(butRect, parms);
                    }
                }

                // MODS

                // Cooking
                if (cmd.Ability.def == AutoCastDefs.CookingCommandDef)
                {
                    if (AutoCastSpecialistCommands.settings.enableAutoCastCookingCommand)
                    {
                        DrawAutoCastIcon(butRect, parms);
                    }
                }

                // Void
                if (cmd.Ability.def == AutoCastDefs.VoidCommandDef)
                {
                    if (AutoCastSpecialistCommands.settings.enableAutoCastVoidCommand)
                    {
                        DrawAutoCastIcon(butRect, parms);
                    }
                }

                // VIE-Memes, Majordomo
                if (cmd.Ability.def == AutoCastDefs.MajordomoWorkCommandDef)
                {
                    if (AutoCastSpecialistCommands.settings.enableAutoCastMajordomoWorkCommand)
                    {
                        DrawAutoCastIcon(butRect, parms);
                    }
                }
            }
        }

        private static void DrawAutoCastIcon(Rect butRect, GizmoRenderParms parms, Texture2D tex = null)
        {
            float size = parms.shrunk ? 12f : 24f;
            Rect position = new(butRect.x + butRect.width - size, butRect.y, size, size);
            GUI.DrawTexture(position, tex ?? AutoCastTex);
        }

        [HarmonyPatch(typeof(Command_Ability), nameof(Command_Ability.ProcessInput))]
        public static class Patch_Command_Ability_ProcessInput
        {
            public static bool Prefix(Command_Ability __instance, Event ev)
            {
                if (__instance?.Ability?.def == null)
                    return true;

                if (__instance.Ability.def == AutoCastDefs.FarmingCommandDef ||
                    __instance.Ability.def == AutoCastDefs.MiningCommandDef ||
                    __instance.Ability.def == AutoCastDefs.ProductionCommandDef ||
                    __instance.Ability.def == AutoCastDefs.ResearchCommandDef ||
                    __instance.Ability.def == AutoCastDefs.CookingCommandDef ||
                    __instance.Ability.def == AutoCastDefs.VoidCommandDef ||
                    __instance.Ability.def == AutoCastDefs.MajordomoWorkCommandDef)
                {
                    if (ev?.button == 1 || Event.current?.button == 1)
                        return false;
                }

                return true;
            }
        }
    }
}
