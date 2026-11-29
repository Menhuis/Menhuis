using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace KeepConverting
{
    [StaticConstructorOnStartup]
    public static class HarmonyPatches
    {
        static HarmonyPatches()
        {
            var harmony = new Harmony("net.linnun.keepconverting");
            harmony.PatchAll();
        }

        private static readonly Texture2D AutoConvertIcon = ContentFinder<Texture2D>.Get("UI/KeepConvertingIcon");

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
        public static class Patch_Pawn_GetGizmos
        {
            public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
            {
                foreach (var gizmo in __result)
                    yield return gizmo;

                Ability convertAbility = KeepConvertingUtils.GetIdeoAbility(__instance, KeepConvertingUtils.ConvertDef) ?? KeepConvertingUtils.GetIdeoAbility(__instance, KeepConvertingUtils.ConvertDefExaltedPriesthood);
                if (convertAbility == null || !__instance.IsColonistPlayerControlled || !convertAbility.GetGizmos().Any()) yield break;

                // Check if the pawn has a target set for auto-conversion
                CompConvertAuto comp = __instance.GetComp<CompConvertAuto>();
                if (comp != null && comp.convertTarget != null && !comp.convertTarget.Destroyed)
                {
                    yield return new Command_Action
                    {
                        defaultLabel = "KC_GizmoKeepConvertingCancelLabel".Translate(comp.convertTarget.Name.ToStringShort),
                        defaultDesc = "KC_GizmoKeepConvertingCancelDesc".Translate(),
                        icon = AutoConvertIcon,
                        action = () =>
                        {
                            comp.convertTarget = null;
                            SoundDefOf.Tick_Low.PlayOneShotOnCamera();
                        }
                    };
                }
                else
                {
                    var x = convertAbility.verb?.verbProps?.targetParams;

                    TargetingParameters convertTargetParameters = convertAbility.verb?.verbProps?.targetParams ?? TargetingParameters.ForColonist();
                    CompAbilityEffect_Convert convertComp = convertAbility.comps.OfType<CompAbilityEffect_Convert>().FirstOrDefault();

                    yield return new Command_Target
                    {
                        defaultLabel = "KC_GizmoKeepConvertingLabel".Translate(),
                        defaultDesc = "KC_GizmoKeepConvertingDesc".Translate(),
                        icon = AutoConvertIcon,

                        targetingParams = new TargetingParameters
                        {
                            canTargetAnimals = convertTargetParameters.canTargetAnimals,
                            canTargetBloodfeeders = convertTargetParameters.canTargetBloodfeeders,
                            canTargetBuildings = convertTargetParameters.canTargetBuildings,
                            canTargetCorpses = convertTargetParameters.canTargetCorpses,
                            canTargetEntities = convertTargetParameters.canTargetEntities,
                            canTargetFires = convertTargetParameters.canTargetFires,
                            canTargetHumans = convertTargetParameters.canTargetHumans,
                            canTargetItems = convertTargetParameters.canTargetItems,
                            canTargetLocations = convertTargetParameters.canTargetLocations,
                            canTargetMechs = convertTargetParameters.canTargetMechs,
                            canTargetPawns = convertTargetParameters.canTargetPawns,
                            canTargetPlants = convertTargetParameters.canTargetPlants,
                            canTargetSelf = convertTargetParameters.canTargetSelf,
                            canTargetSubhumans = convertTargetParameters.canTargetSubhumans,
                            validator = target =>
                            {
                                if (target.Thing is Pawn pawnTarget)
                                {
                                    return convertComp != null && convertComp.Valid(new LocalTargetInfo(pawnTarget));
                                }
                                return false;
                            }
                        },
                        action = target =>
                        {
                            if (target.Thing is Pawn pawnTarget)
                            {
                                if (comp == null)
                                {
#if DEBUG
                                    Log.Message("[KeepConverting] Adding CompConvertAuto to pawn. This should never happen.");
#endif
                                    comp = new CompConvertAuto { parent = __instance };
                                    comp.Initialize(new CompProperties_ConvertAuto());
                                    __instance.AllComps.Add(comp);
                                }
                                comp.convertTarget = pawnTarget;
                                comp.convertIdeo = __instance.Ideo;
                                GameComponent_ConvertWatcher.tickNow = true;

                                ((GameComponent_ConvertWatcher)Current.Game.GetComponent<GameComponent_ConvertWatcher>()).RegisterPawn(__instance);
                            }
                        }
                    };
                }
            }
        }

        [StaticConstructorOnStartup]
        [HarmonyPatch(typeof(Command), "GizmoOnGUIInt", [typeof(Rect), typeof(GizmoRenderParms)])]
        public static class Patch_Command_GizmoOnGUIInt_DrawExtraInfo
        {
            public static readonly Texture2D AutoCastTex = ContentFinder<Texture2D>.Get("UI/CheckAuto", false); // use VFE icon, if available
            public static readonly Texture2D FallbackAutoCastTex = ContentFinder<Texture2D>.Get("UI/CheckAutoFallback");

            [HarmonyPostfix]
            public static void Postfix(Command __instance, GizmoResult __result, Rect butRect, GizmoRenderParms parms)
            {
                // find auto convert cancel by desc
                if (__instance.defaultDesc == "KC_GizmoKeepConvertingCancelDesc".Translate())
                {
                    var size = parms.shrunk ? 12f : 24f;
                    Rect position = new Rect(butRect.x + butRect.width - size, butRect.y, size, size);
                    GUI.DrawTexture(position, AutoCastTex ?? FallbackAutoCastTex);
                }
            }
        }
    }
}
