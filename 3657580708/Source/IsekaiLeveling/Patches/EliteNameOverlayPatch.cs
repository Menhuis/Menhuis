using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;
using IsekaiLeveling.MobRanking;
using IsekaiLeveling.WorldBoss;

using IsekaiLeveling.UI;

namespace IsekaiLeveling.Patches
{
    /// <summary>
    /// Draw elite mob names above their heads with smooth fade animation.
    /// Guarded: uses string method name for stability across versions.
    /// </summary>
    [StaticConstructorOnStartup]
    [HarmonyPatch]
    public static class Patch_EliteNameOverlay
    {
        static bool Prepare()
        {
            var method = AccessTools.Method(typeof(PawnUIOverlay), "DrawPawnGUIOverlay");
            if (method == null)
            {
                Log.Warning("[Isekai] PawnUIOverlay.DrawPawnGUIOverlay not found \u2014 elite name overlay patch skipped");
                return false;
            }
            return true;
        }

        static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(PawnUIOverlay), "DrawPawnGUIOverlay");
        }
        // Cached reflection field — resolved once, not per frame
        private static readonly FieldInfo pawnField = AccessTools.Field(typeof(PawnUIOverlay), "pawn");

        // Cached texture for elite title background
        private static Texture2D eliteTitleBg;
        private static Texture2D worldBossTitleBg;
        private static Texture2D bossHealthBarBg;
        private static Texture2D healthBarFillTex;
        private static bool textureLoaded = false;

        // Animation state tracking
        private class AnimationState
        {
            public float progress = 0f;      // 0 = hidden, 1 = fully visible
            public bool isHovering = false;
            public float lastUpdateTime = 0f;
        }

        private static Dictionary<int, AnimationState> animationStates = new Dictionary<int, AnimationState>();
        private const float ANIMATION_DURATION = 0.25f; // 0.25 seconds for smooth animation

        private static void LoadTexture()
        {
            if (textureLoaded) return;
            textureLoaded = true;
            eliteTitleBg = ContentFinder<Texture2D>.Get("UI/elite_title", false);
            worldBossTitleBg = ContentFinder<Texture2D>.Get("UI/worldboss_title", false);
            bossHealthBarBg = ContentFinder<Texture2D>.Get("UI/bosshealthbar", false);
            // Create a simple white 1x1 texture for the health fill bar
            healthBarFillTex = SolidColorMaterials.NewSolidColorTexture(Color.white);
        }

        // Cubic bezier easing (ease-in-out) for smooth animation
        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f
                ? 4f * t * t * t
                : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }

        [HarmonyPostfix]
        public static void Postfix(PawnUIOverlay __instance)
        {
            // Early-out: skip ALL work when the overlay is disabled (perf-critical)
            if (IsekaiMod.Settings != null && !IsekaiMod.Settings.ShowEliteMobTitles)
                return;

            if (pawnField == null) return;

            // Load texture if needed
            LoadTexture();

            Pawn pawn = pawnField.GetValue(__instance) as Pawn;
            if (pawn == null || !pawn.Spawned) return;

            // An addon boss can opt into this overlay explicitly, and doing so
            // has to bypass BOTH ordinary gates. Humanlikes are excluded here
            // because the overlay was written for creatures — and they are also
            // excluded from MobRankComponent entirely (MobRankInjector skips
            // every humanlike), so a humanlike boss could never satisfy the
            // rank-comp requirement below either. Without this the Dungeons
            // tower warden, a hand-authored humanlike, could never show a boss
            // bar no matter what it registered.
            bool optedIn = WorldBossSizePatch.ShowsBossBar(pawn);

            var rankComp = pawn.TryGetComp<MobRankComponent>();
            if (!optedIn)
            {
                if (pawn.RaceProps != null && pawn.RaceProps.Humanlike) return;
                if (rankComp == null) return;
                if (!rankComp.IsInitialized) return;
                if (!rankComp.IsElite) return;
            }

            if (pawn.Name == null) return;
            string nameText = pawn.Name.ToStringShort;
            if (string.IsNullOrWhiteSpace(nameText)) return;

            // Only show when zoomed in enough (Close or Middle zoom only)
            CameraZoomRange currentZoom = Find.CameraDriver.CurrentZoom;
            if (currentZoom != CameraZoomRange.Closest && currentZoom != CameraZoomRange.Close && currentZoom != CameraZoomRange.Middle) return;

            // Check if hovering
            IntVec3 mouseCell = Verse.UI.MouseCell();
            bool isHovering = false;
            float bodySize = pawn.BodySize; // Get body size once for reuse
            if (mouseCell.InBounds(pawn.Map))
            {
                float distToPawn = (mouseCell.ToVector3() - pawn.Position.ToVector3()).MagnitudeHorizontal();
                // Cap detection radius for world bosses so their huge bodySize doesn't make the hitbox too large
                float clampedBodySize = Mathf.Min(bodySize, 3f);
                float detectionRadius = Mathf.Max(clampedBodySize, 1.5f) + 0.5f;
                isHovering = distToPawn <= detectionRadius;
            }

            // Get or create animation state
            int pawnId = pawn.thingIDNumber;
            if (!animationStates.TryGetValue(pawnId, out AnimationState state))
            {
                state = new AnimationState();
                animationStates[pawnId] = state;
            }

            // Update animation progress
            float currentTime = IsekaiAnimations.Now;
            float deltaTime = currentTime - state.lastUpdateTime;
            state.lastUpdateTime = currentTime;

            if (isHovering && state.progress < 1f)
            {
                // Fade in
                state.progress = Mathf.Min(1f, state.progress + deltaTime / ANIMATION_DURATION);
            }
            else if (!isHovering && state.progress > 0f)
            {
                // Fade out
                state.progress = Mathf.Max(0f, state.progress - deltaTime / ANIMATION_DURATION);
            }

            state.isHovering = isHovering;

            // Don't render if fully hidden
            if (state.progress <= 0f)
            {
                // Clean up old entries — avoid LINQ allocations on this render-hot path
                if (animationStates.Count > 100)
                {
                    CleanupStaleAnimationStates();
                }
                return;
            }

            // Apply easing curve
            float easedProgress = EaseInOutCubic(state.progress);
            float alpha = easedProgress;

            // Staggered title animation: title fades in after health bar, fades out before it
            float titleDelayNorm = 0.3f; // title starts at 40% of overall progress
            float titleProgress = Mathf.Clamp01((state.progress - titleDelayNorm) / (1f - titleDelayNorm));
            float titleEased = EaseInOutCubic(titleProgress);
            float titleAlpha = titleEased;

            Color oldColor = GUI.color;
            TextAnchor oldAnchor = Text.Anchor;
            GameFont oldFont = Text.Font;

            // MEASURED BEFORE IT IS POSITIONED, which is the whole fix.
            //
            // Every piece of this overlay is drawn DOWNWARD from labelPos: the
            // title background starts at labelPos.y, and the boss health bar
            // starts below that again. So how far up the anchor has to go
            // depends on how TALL the stack about to be drawn is — and the boss
            // stack (title + gap + health bar, ~103px) is three times an elite's
            // bare title strip (34px). The old code moved up by a fixed
            // 45 + bodySize*15 regardless, which was tuned against the 34.
            //
            // Creature bosses got away with it by accident: WorldBossSizePatch
            // postfixes Pawn.BodySize by 2.5x, so a big creature's term alone
            // was 75-150px and covered the difference. A HUMANLIKE boss has a
            // BodySize of 1 no matter how it is drawn, so the term was 15px, and
            // the bar landed roughly 40px inside her.
            Text.Font = GameFont.Small;
            string fullText = "★ " + nameText;
            float textWidth = Text.CalcSize(fullText).x;

            bool isWorldBoss = WorldBossSizePatch.ShowsBossBar(pawn);
            float bgWidth;
            float bgHeight;
            Texture2D titleBgTex;

            if (isWorldBoss && worldBossTitleBg != null)
            {
                // World boss background scales proportionally with text (native 200x60)
                bgWidth = Mathf.Max(textWidth + 60f, 200f);
                float scale = bgWidth / 200f;
                bgHeight = 60f * scale;
                titleBgTex = worldBossTitleBg;
            }
            else
            {
                // Regular elites use elastic background scaled to text
                bgWidth = Mathf.Max(textWidth + 30f, 120f);
                bgHeight = 34f;
                titleBgTex = eliteTitleBg;
            }

            // The health bar's own geometry, hoisted so the anchor can allow for
            // it. Drawn from the same numbers further down.
            bool drawsHealthBar = isWorldBoss && pawn.health != null;
            float hpBarWidth = 220f;
            float hpBarHeight = 87f * (hpBarWidth / 471f);
            float stackHeight = bgHeight + (drawsHealthBar ? 2f + hpBarHeight : 0f);

            // HOW TALL THE PAWN IS DRAWN, which BodySize does not know.
            // BodySize is a gameplay stat; a pawn's on-screen height is its body
            // type's bodyGraphicScale, which is how an authored boss can be
            // visibly larger than a colonist while still measuring 1. Vanilla
            // averages the two components (PawnRenderNodeWorker), so this does
            // too rather than inventing its own convention.
            //
            // Applied as a WORLD offset, not a pixel one: LabelDrawPosFor's
            // parameter shifts drawPos before projecting, so the clearance grows
            // and shrinks with zoom the way the sprite does. A pixel constant
            // would be right at one zoom level and wrong at every other. A pawn
            // sprite is about 1.5 cells tall, so the extra reaches half of that
            // above centre.
            float renderScale = 1f;
            RimWorld.BodyTypeDef drawnBody = pawn.story?.bodyType;
            if (drawnBody != null)
                renderScale = (drawnBody.bodyGraphicScale.x + drawnBody.bodyGraphicScale.y) * 0.5f;
            // An opted-in render scale (WorldBossSizePatch.RegisterRenderScale)
            // is the size lever that actually works, and bodyGraphicScale does
            // not see it: the Dungeons tower warden draws at 3x+ with a body
            // type of 1, which put her bar inside her own sprite. Real world
            // bosses are left on their tuned path (BodySize carries their 2.5x).
            if (!WorldBossSizePatch.IsWorldBoss(pawn))
                renderScale = Mathf.Max(renderScale, WorldBossSizePatch.RenderScaleFor(pawn));
            float extraWorldZ = renderScale > 1f ? (renderScale - 1f) * 0.75f : 0f;

            Vector2 labelPos = GenMapUI.LabelDrawPosFor(pawn, extraWorldZ);

            // 11 + bodySize*15 is the OLD 45 + bodySize*15 with the elite
            // stack's own 34px taken back out of it, so an ordinary elite label
            // lands exactly where it always did and only the taller stacks move.
            labelPos.y -= 11f + (bodySize * 15f) + stackHeight;

            // Add vertical slide-up animation (starts 20 pixels below, moves up)
            float verticalOffset = (1f - easedProgress) * 20f;
            labelPos.y += verticalOffset;

            // Draw background texture with alpha
            if (titleBgTex != null)
            {
                Rect bgRect = new Rect(labelPos.x - bgWidth / 2f, labelPos.y, bgWidth, bgHeight);
                GUI.color = new Color(1f, 1f, 1f, titleAlpha);
                GUI.DrawTexture(bgRect, titleBgTex);
            }

            float currentX = labelPos.x - textWidth / 2f;
            float textY = labelPos.y + (bgHeight - 20f) / 2f + 6f; // Vertically center text in background, nudged down

            // Draw star in rank color with delayed title alpha
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            float starWidth = Text.CalcSize("★ ").x;
            Rect starRect = new Rect(currentX, textY, starWidth, 24f);
            // World boss star matches health bar crimson; regular elites use rank color
            // rankComp can be null now: an opted-in humanlike has no rank comp
            // at all. The boss branch never reads it, so only the fallback needs
            // the guard.
            Color starColor = isWorldBoss
                ? new Color(0.431f, 0.082f, 0.153f)
                : (rankComp != null ? rankComp.RankColor : Color.white);
            GUI.color = new Color(starColor.r, starColor.g, starColor.b, titleAlpha);
            Widgets.Label(starRect, "★ ");
            currentX += starWidth;

            // Draw name text in white with delayed title alpha
            float nameWidth = Text.CalcSize(nameText).x;
            Rect nameRect = new Rect(currentX, textY, nameWidth, 24f);
            GUI.color = new Color(1f, 1f, 1f, titleAlpha);
            Widgets.Label(nameRect, nameText);

            // === WORLD BOSS HEALTH BAR ===
            // Draw a health bar below the title for world boss pawns only
            // Background texture is 471x87, fill area inside is 347x44
            if (isWorldBoss && pawn.health != null)
            {
                float hpPct = pawn.health.summaryHealth.SummaryHealthPercent;

                // Geometry hoisted above so the anchor could allow for it;
                // recomputing it here is how the two silently drift apart.
                float scale = hpBarWidth / 471f;

                // Center below the title with a small gap
                float hpBarY = labelPos.y + bgHeight + 2f;
                float hpBarX = labelPos.x - hpBarWidth / 2f;

                // Draw background texture (the ornate frame with skull)
                if (bossHealthBarBg != null)
                {
                    Rect hpBgRect = new Rect(hpBarX, hpBarY, hpBarWidth, hpBarHeight);
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    GUI.DrawTexture(hpBgRect, bossHealthBarBg);
                }

                // Fill area positioned proportionally inside the background
                // In the 471x87 source: fill starts after skull area, y centered
                // Fill area is 347x44
                float fillOffsetX = 92f * scale;
                float fillOffsetY = 21.5f * scale;
                float fillMaxWidth = 347f * scale;
                float fillHeight = 44f * scale;
                float fillWidth = fillMaxWidth * Mathf.Clamp01(hpPct);

                if (fillWidth > 0f && healthBarFillTex != null)
                {
                    Rect fillRect = new Rect(hpBarX + fillOffsetX, hpBarY + fillOffsetY, fillWidth, fillHeight);
                    // Solid crimson fill: #6e1527
                    GUI.color = new Color(0.431f, 0.082f, 0.153f, alpha);
                    GUI.DrawTexture(fillRect, healthBarFillTex);
                }

                // Draw HP percentage text centered on the fill area
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                string hpText = $"{hpPct * 100f:F0}%";
                Rect hpTextAreaRect = new Rect(hpBarX + fillOffsetX, hpBarY, fillMaxWidth, hpBarHeight);
                // Shadow
                GUI.color = new Color(0f, 0f, 0f, alpha * 0.8f);
                Widgets.Label(new Rect(hpTextAreaRect.x + 1f, hpTextAreaRect.y + 1f, hpTextAreaRect.width, hpTextAreaRect.height), hpText);
                // White text
                GUI.color = new Color(1f, 1f, 1f, alpha);
                Widgets.Label(hpTextAreaRect, hpText);
            }

            Text.Anchor = oldAnchor;
            Text.Font = oldFont;
            GUI.color = oldColor;
        }

        /// <summary>
        /// Remove stale animation entries without LINQ to avoid GC pressure on render path.
        /// </summary>
        private static readonly List<int> _staleKeys = new List<int>();
        private static void CleanupStaleAnimationStates()
        {
            _staleKeys.Clear();
            int removed = 0;
            foreach (var kvp in animationStates)
            {
                if (kvp.Value.progress <= 0f && !kvp.Value.isHovering)
                {
                    _staleKeys.Add(kvp.Key);
                    if (++removed >= 50) break;
                }
            }
            for (int i = 0; i < _staleKeys.Count; i++)
                animationStates.Remove(_staleKeys[i]);
        }

        /// <summary>
        /// Clear all state. Called from Game.FinalizeInit to prevent cross-save leaks.
        /// </summary>
        public static void ClearAll()
        {
            animationStates.Clear();
        }
    }
}
