using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using UnityEngine;

namespace IsekaiLeveling.WorldBoss
{
    /// <summary>
    /// Handles visual scaling, hitbox enlargement, and team cohesion for World Boss encounters.
    /// 
    /// SCALING: Pure per-pawn approach. The shared PawnKindDef is NEVER modified.
    /// A Harmony postfix on EVERY PawnRenderNode subclass that overrides GraphicFor
    /// intercepts the graphic and scales it UP for world boss pawns only.
    /// Wave mobs are naturally normal-sized because the def is untouched.
    /// 
    /// INFIGHTING: ManhunterPermanent is used for animal aggression. A postfix on
    /// GenHostility.HostileTo prevents boss-team pawns from targeting each other.
    /// </summary>
    public static class WorldBossSizePatch
    {
        public const float BOSS_SIZE_SCALE = 2.5f;

        // Extra HP multiplier applied ON TOP of the Nation-rank * elite multiplier
        // (so a world boss is meaningfully tankier than a "regular" Nation-rank
        // creature would be). The full chain ends up roughly at:
        //
        //   bodyPartHP × HealthScale × HEALTH_SCALE_BOOST × rank(12) × elite(1.2) × HEALTH_BOOST
        //   = bodyPartHP × HealthScale × 3 × 12 × 1.2 × 5  ≈  216×
        //
        // Tuned so a Nation boss can survive a player + raid dogpile but still
        // dies in a sustained ~minute-long fight with high-DPS weapons.
        public const float BOSS_HEALTH_BOOST = 5f;
        public const float HEALTH_SCALE_BOOST = 3f;

        // Per-pawn tracking — re-populated on load via WorldBossMapComponent.ExposeData
        private static readonly HashSet<int> worldBossIds = new HashSet<int>();
        private static readonly HashSet<int> bossTeamIds = new HashSet<int>(); // boss + wave mobs

        // ─────────────────────────────────────────────
        //  Registration
        // ─────────────────────────────────────────────

        public static void RegisterWorldBoss(Pawn pawn)
        {
            if (pawn == null) return;
            worldBossIds.Add(pawn.thingIDNumber);
            bossTeamIds.Add(pawn.thingIDNumber);
            Log.Message($"[Isekai WorldBoss] Registered world boss: {pawn.LabelCap} (ID: {pawn.thingIDNumber})");
            ForceGraphicsRefresh(pawn);
        }

        /// <summary>
        /// Pawns that show the world-boss health bar WITHOUT being world bosses.
        ///
        /// Registering a real world boss brings the whole package: 2.5x visual
        /// scale, the health multipliers, the infighting exemption. An addon
        /// boss that is already tuned — the Dungeons tower warden is a
        /// hand-authored Nation character — wants the BAR and none of the rest,
        /// so it opts into just that.
        ///
        /// Runtime-only by design: the pawn re-registers on spawn, and a stale
        /// id for a dead pawn costs one int in a set until the game ends.
        /// </summary>
        private static readonly HashSet<int> bossBarIds = new HashSet<int>();

        /// <summary>
        /// Pawns drawn larger than life WITHOUT being world bosses.
        ///
        /// Same reasoning as the boss bar: registering a real world boss brings
        /// the whole package - the 2.5x scale, the health multipliers, the
        /// infighting exemption - and an addon boss that is already hand-tuned
        /// wants only the size. This is the ONE mechanism in the game that
        /// actually resizes a pawn, so anything wanting to look bigger has to
        /// come through here.
        ///
        /// Runtime-only by design, like the bar: the pawn re-registers on spawn.
        /// </summary>
        private static readonly Dictionary<int, float> renderScales = new Dictionary<int, float>();

        /// <summary>Draw this pawn at the given multiple of its normal size.</summary>
        public static void RegisterRenderScale(Pawn pawn, float scale)
        {
            if (pawn != null && scale > 0f)
                renderScales[pawn.thingIDNumber] = scale;
        }

        /// <summary>
        /// How large to draw this pawn: a world boss's fixed scale, an explicit
        /// opt-in, or 1 for everybody else.
        /// </summary>
        public static float RenderScaleFor(Pawn pawn)
        {
            if (pawn == null)
                return 1f;
            if (IsWorldBoss(pawn))
                return BOSS_SIZE_SCALE;
            return renderScales.TryGetValue(pawn.thingIDNumber, out float s) ? s : 1f;
        }

        /// <summary>Show the boss health bar on this pawn, changing nothing else about it.</summary>
        public static void RegisterBossBar(Pawn pawn)
        {
            if (pawn != null)
                bossBarIds.Add(pawn.thingIDNumber);
        }

        /// <summary>True for real world bosses AND for anything that opted into the bar.</summary>
        public static bool ShowsBossBar(Pawn pawn) =>
            pawn != null && (IsWorldBoss(pawn) || bossBarIds.Contains(pawn.thingIDNumber));

        public static void RegisterWaveMob(Pawn pawn)
        {
            if (pawn == null) return;
            bossTeamIds.Add(pawn.thingIDNumber);
        }

        public static void UnregisterWorldBoss(Pawn pawn)
        {
            if (pawn == null) return;
            worldBossIds.Remove(pawn.thingIDNumber);
            bossTeamIds.Remove(pawn.thingIDNumber);
            ForceGraphicsRefresh(pawn);
        }

        public static void ClearAll()
        {
            worldBossIds.Clear();
            bossTeamIds.Clear();
        }

        public static bool IsWorldBoss(Pawn pawn)
        {
            return pawn != null && worldBossIds.Contains(pawn.thingIDNumber);
        }

        // ─────────────────────────────────────────────
        //  Graphics Refresh
        // ─────────────────────────────────────────────

        public static void ForceGraphicsRefresh(Pawn pawn)
        {
            try
            {
                if (pawn?.Drawer == null) return;
                var renderer = pawn.Drawer.renderer;
                if (renderer == null) return;

                MethodInfo setDirty = AccessTools.Method(renderer.GetType(), "SetAllGraphicsDirty");
                if (setDirty != null)
                {
                    setDirty.Invoke(renderer, null);
                    return;
                }

                FieldInfo graphicsField = AccessTools.Field(renderer.GetType(), "graphics");
                if (graphicsField != null)
                {
                    object graphics = graphicsField.GetValue(renderer);
                    MethodInfo resolve = AccessTools.Method(graphics?.GetType(), "ResolveAllGraphics");
                    resolve?.Invoke(graphics, null);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai WorldBoss] ForceGraphicsRefresh failed: {ex.Message}");
            }
        }

        // ─────────────────────────────────────────────
        //  Harmony Patches
        // ─────────────────────────────────────────────

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                // 1) Pawn.BodySize — hitbox scaling for world bosses
                var bodySizeGetter = AccessTools.PropertyGetter(typeof(Pawn), "BodySize");
                if (bodySizeGetter != null)
                {
                    harmony.Patch(bodySizeGetter,
                        postfix: new HarmonyMethod(typeof(WorldBossSizePatch), nameof(BodySize_Postfix)));
                    Log.Message("[Isekai WorldBoss] BodySize hitbox patch applied");
                }

                // 1b) Pawn.HealthScale — body part HP scaling for world bosses.
                //     BodyPartDef.GetMaxHealth multiplies by HealthScale, so boosting
                //     HealthScale is the cleanest way to scale every body part at once
                //     without a per-part patch. The existing rank multiplier in
                //     MobRankStatPatches stacks on top of this.
                var healthScaleGetter = AccessTools.PropertyGetter(typeof(Pawn), "HealthScale");
                if (healthScaleGetter != null)
                {
                    harmony.Patch(healthScaleGetter,
                        postfix: new HarmonyMethod(typeof(WorldBossSizePatch), nameof(HealthScale_Postfix)));
                    Log.Message("[Isekai WorldBoss] HealthScale body-HP patch applied");
                }

                // 2) Patch EVERY PawnRenderNode subclass that overrides GraphicFor.
                //    The base class patch alone doesn't work — Harmony postfixes on a
                //    virtual method do NOT fire for overriding implementations.
                //    We must patch each override individually.
                PatchAllGraphicForOverrides(harmony);

                // 2b) HUMANLIKE MESHES. Step 2 alone never resized a humanlike:
                //     every humanlike node takes its mesh from
                //     HumanlikeMeshPoolUtility (a fixed 1.5-cell quad, times the
                //     Biotech life-stage factor) and never reads the graphic's
                //     drawSize, which only animal nodes use. So the Dungeons
                //     tower warden (a Human, RegisterRenderScale 3.5x) drew at
                //     exactly colonist size however her scale was set. Scaling
                //     the mesh here is what makes a registered scale real for a
                //     humanlike, and it does nothing for animals, which never
                //     call these.
                PatchHumanlikeMesh(harmony, nameof(HumanlikeMeshPoolUtility.GetHumanlikeBodySetForPawn));
                PatchHumanlikeMesh(harmony, nameof(HumanlikeMeshPoolUtility.GetHumanlikeHeadSetForPawn));
                PatchHumanlikeMesh(harmony, nameof(HumanlikeMeshPoolUtility.GetHumanlikeHairSetForPawn));
                PatchHumanlikeMesh(harmony, nameof(HumanlikeMeshPoolUtility.GetHumanlikeBeardSetForPawn));

                // 2c) ZOOMED-OUT CROP. Past camera zoom 18, vanilla stops
                //     drawing humanlikes live and blits them from a shared
                //     atlas whose frames are a fixed 128 px (PawnTextureAtlas
                //     .FrameSize), sized for a normal pawn. A scaled pawn
                //     overflows that frame and is cut to a one-tile square the
                //     moment the player zooms out. Asking for disableCache
                //     keeps scaled pawns on the live path at every zoom; it
                //     costs nothing for anyone else and one live draw per
                //     scaled pawn.
                MethodInfo preRender = AccessTools.Method(typeof(PawnRenderer), "ParallelGetPreRenderResults");
                if (preRender != null)
                    harmony.Patch(preRender,
                        prefix: new HarmonyMethod(typeof(WorldBossSizePatch), nameof(PreRender_Prefix)));
                else
                    Log.Warning("[Isekai WorldBoss] PawnRenderer.ParallelGetPreRenderResults not found; scaled humanlikes will crop when zoomed out.");

                // 3) GenHostility.HostileTo — prevent boss-team infighting.
                MethodInfo hostileTo = AccessTools.Method(typeof(GenHostility), "HostileTo",
                    new[] { typeof(Thing), typeof(Thing) });
                if (hostileTo != null)
                {
                    harmony.Patch(hostileTo,
                        postfix: new HarmonyMethod(typeof(WorldBossSizePatch),
                            nameof(HostileTo_Postfix)));
                    Log.Message("[Isekai WorldBoss] HostileTo patch applied (boss-team cohesion)");
                }
                else
                {
                    Log.Warning("[Isekai WorldBoss] GenHostility.HostileTo not found!");
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai WorldBoss] Patch failed: {ex.Message}");
            }
        }

        private static void PatchHumanlikeMesh(Harmony harmony, string methodName)
        {
            MethodInfo m = AccessTools.Method(typeof(HumanlikeMeshPoolUtility), methodName);
            if (m == null)
            {
                Log.Warning($"[Isekai WorldBoss] HumanlikeMeshPoolUtility.{methodName} not found; humanlike render scale will not apply to it.");
                return;
            }
            harmony.Patch(m, postfix: new HarmonyMethod(typeof(WorldBossSizePatch), nameof(HumanlikeMesh_Postfix)));
        }

        /// <summary>
        /// Scales a humanlike mesh set by the pawn's registered render scale.
        /// Reads the size back off the mesh vanilla chose (a plane in x/z), so
        /// it inherits the life-stage and hair/beard sizing without restating
        /// any of it, and MeshPool caches the result by size.
        /// </summary>
        public static void HumanlikeMesh_Postfix(ref GraphicMeshSet __result, Pawn pawn)
        {
            try
            {
                if (__result == null || pawn == null) return;
                float scale = RenderScaleFor(pawn);
                if (scale <= 1.0001f) return;

                Mesh mesh = __result.MeshAt(Rot4.South);
                if (mesh == null) return;
                Vector3 size = mesh.bounds.size;
                if (size.x <= 0.001f || size.z <= 0.001f) return;
                __result = MeshPool.GetMeshSetForSize(size.x * scale, size.z * scale);
            }
            catch { }
        }

        /// <summary>Keeps scaled pawns off the fixed-size zoomed-out atlas (see 2c above).</summary>
        public static void PreRender_Prefix(Pawn ___pawn, ref bool disableCache)
        {
            if (!disableCache && ___pawn != null && RenderScaleFor(___pawn) > 1.0001f)
                disableCache = true;
        }

        /// <summary>
        /// Discovers and patches ALL PawnRenderNode subclasses that override GraphicFor(Pawn).
        /// This is the nuclear option — we don't guess which subclass handles animal bodies,
        /// we patch every single one of them so our postfix always fires.
        /// </summary>
        private static void PatchAllGraphicForOverrides(Harmony harmony)
        {
            // First, find the base PawnRenderNode type
            Type baseNodeType = AccessTools.TypeByName("Verse.PawnRenderNode")
                ?? AccessTools.TypeByName("PawnRenderNode");

            if (baseNodeType == null)
            {
                Log.Warning("[Isekai WorldBoss] PawnRenderNode type not found! Visual scaling will not work.");
                return;
            }

            // Get the base GraphicFor method
            MethodInfo baseMethod = AccessTools.Method(baseNodeType, "GraphicFor",
                new[] { typeof(Pawn) });

            if (baseMethod == null)
            {
                Log.Warning("[Isekai WorldBoss] PawnRenderNode.GraphicFor(Pawn) not found! Visual scaling will not work.");
                return;
            }

            // Patch the base class
            var postfix = new HarmonyMethod(typeof(WorldBossSizePatch), nameof(GraphicFor_Postfix));
            harmony.Patch(baseMethod, postfix: postfix);
            Log.Message("[Isekai WorldBoss] Patched PawnRenderNode.GraphicFor (base)");

            // Find ALL subclasses and patch any that override GraphicFor
            int patchCount = 0;
            foreach (Type subType in baseNodeType.Assembly.GetTypes())
            {
                if (!subType.IsSubclassOf(baseNodeType)) continue;
                if (subType.IsAbstract) continue;

                try
                {
                    // Check if this subclass declares its own GraphicFor override
                    MethodInfo overrideMethod = subType.GetMethod("GraphicFor",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                        null, new[] { typeof(Pawn) }, null);

                    if (overrideMethod != null)
                    {
                        harmony.Patch(overrideMethod, postfix: postfix);
                        patchCount++;
                        Log.Message($"[Isekai WorldBoss] Patched {subType.Name}.GraphicFor");
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning($"[Isekai WorldBoss] Failed to patch {subType.Name}: {ex.Message}");
                }
            }

            Log.Message($"[Isekai WorldBoss] Total GraphicFor patches: {patchCount + 1} (base + {patchCount} overrides)");
        }

        // ─────────────────────────────────────────────
        //  Postfix: Pawn.BodySize (hitbox)
        // ─────────────────────────────────────────────

        public static void BodySize_Postfix(ref float __result, Pawn __instance)
        {
            if (__instance != null && worldBossIds.Contains(__instance.thingIDNumber))
            {
                __result *= BOSS_SIZE_SCALE;
            }
        }

        // ─────────────────────────────────────────────
        //  Postfix: Pawn.HealthScale (body part HP)
        //  Vanilla BodyPartDef.GetMaxHealth = baseHP * HealthScale.
        //  Boosting HealthScale here scales every body part on the boss in one
        //  shot, without needing a per-part patch.
        // ─────────────────────────────────────────────

        public static void HealthScale_Postfix(ref float __result, Pawn __instance)
        {
            if (__instance != null && worldBossIds.Contains(__instance.thingIDNumber))
            {
                __result *= HEALTH_SCALE_BOOST;
            }
        }

        // ─────────────────────────────────────────────
        //  Postfix: PawnRenderNode*.GraphicFor
        //  Scales UP boss graphics only.
        //  Wave mobs and all other pawns are untouched.
        //  No shared def mutation occurs anywhere.
        // ─────────────────────────────────────────────

        public static void GraphicFor_Postfix(ref Graphic __result, Pawn pawn)
        {
            try
            {
                if (__result == null || pawn == null) return;

                // World bosses and anything that opted in. 1 means leave it
                // alone, which is every other pawn in the game.
                float scale = RenderScaleFor(pawn);
                if (scale <= 1.0001f) return;

                Vector2 scaledSize = __result.drawSize * scale;

                // GraphicDatabase.Get caches by (type, path, shader, drawSize, color, colorTwo).
                // Requesting a different drawSize returns a distinct cached Graphic.
                Graphic newGraphic = GraphicDatabase.Get(
                    __result.GetType(),
                    __result.path,
                    __result.Shader,
                    scaledSize,
                    __result.color,
                    __result.colorTwo);

                if (newGraphic != null)
                    __result = newGraphic;
            }
            catch { }
        }

        // ─────────────────────────────────────────────
        //  Postfix: GenHostility.HostileTo
        //  Prevents boss-team pawns from attacking
        //  each other despite ManhunterPermanent.
        // ─────────────────────────────────────────────

        public static void HostileTo_Postfix(ref bool __result, Thing a, Thing b)
        {
            if (!__result) return;
            if (bossTeamIds.Count == 0) return;

            Pawn pawnA = a as Pawn;
            Pawn pawnB = b as Pawn;
            if (pawnA == null || pawnB == null) return;

            if (bossTeamIds.Contains(pawnA.thingIDNumber) &&
                bossTeamIds.Contains(pawnB.thingIDNumber))
            {
                __result = false;
            }
        }
    }
}
