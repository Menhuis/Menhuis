using System.Collections.Generic;
using System.Linq;
using IsekaiLeveling.Quests;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using System.Runtime.CompilerServices;

namespace GuildFactionAddon
{
    /// <summary>
    /// Quest Board UI window. Custom-skinned with the textures under
    /// Textures/QuestBoardUI/ to match the design mockup. Row backgrounds
    /// use the wide banner texture; the dialog also runs smooth open/close
    /// scale-fade animations and per-row / per-button hover lerps.
    /// </summary>
    public class Dialog_GuildQuestBoard : Window
    {
        // Window
        private const float WindowW = 1280f;
        private const float WindowH = 880f;

        // Header
        private const float HeaderH        = 110f;
        private const float HeaderPadX     = 48f;
        private const float HeaderPadY     = 30f;
        private const float HeaderIconSize = 64f;
        private const float CloseSize      = 38f;

        // Row
        private const float RowGap        = 14f;
        private const float RowH          = 132f;
        private const float RowPadX       = 36f;
        private const float RankFrameSize = 110f;
        private const float HuntIconSize  = 28f;
        private const float SmallIconSize = 22f;
        private const float AcceptW       = 168f;
        private const float AcceptH       = 60f;

        // Footer
        private const float FooterH        = 60f;
        private const float FooterIconSize = 28f;

        // Animation
        private const float OpenAnimDuration  = 0.22f;
        private const float CloseAnimDuration = 0.18f;
        private const float HoverLerpSpeed    = 9f; // 1/seconds

        // Colors
        private static readonly Color GoldText   = new Color(0.91f, 0.69f, 0.30f);
        private static readonly Color BodyText   = new Color(0.95f, 0.95f, 0.95f);
        private static readonly Color SubtleText = new Color(0.74f, 0.74f, 0.74f);

        private Vector2 scrollPos;

        // Animation state.
        private float openedAt;
        private float closingAt = -1f;
        private float lastFrameTime;
        private float closeBtnHover;
        private readonly Dictionary<int, float> rowHover    = new Dictionary<int, float>();
        private readonly Dictionary<int, float> acceptHover = new Dictionary<int, float>();

        public override Vector2 InitialSize => new Vector2(WindowW, WindowH);

        public Dialog_GuildQuestBoard()
        {
            forcePause = false;
            doCloseX = false;          // Custom close button.
            doCloseButton = false;
            absorbInputAroundWindow = true;
            closeOnAccept = false;
            closeOnCancel = true;
            draggable = true;
            // Suppress vanilla bg + shadow — they don't scale with our open/close
            // animation, so during the lerp the vanilla rounded box would show
            // through the edges. Our background texture replaces them entirely.
            doWindowBackground = false;
            drawShadow = false;
        }

        protected override float Margin => 0f; // We paint the background ourselves.

        public override void PreOpen()
        {
            base.PreOpen();
            openedAt = Time.realtimeSinceStartup;
            closingAt = -1f;
            lastFrameTime = 0f;
            rowHover.Clear();
            acceptHover.Clear();
            closeBtnHover = 0f;
            GuildQuestBoardWorldComponent.Get()?.TryRefresh();
        }

        public override void Close(bool doCloseSound = true)
        {
            if (closingAt > 0f) return;             // Already animating out.
            closingAt = Time.realtimeSinceStartup;
            if (doCloseSound)
                SoundDefOf.Click?.PlayOneShotOnCamera();
        }

        public override void DoWindowContents(Rect inRect)
        {
            // ── Frame timing ──────────────────────────────────────
            float now = Time.realtimeSinceStartup;
            float dt = lastFrameTime > 0f ? Mathf.Min(0.05f, now - lastFrameTime) : 0f;
            lastFrameTime = now;

            // ── Open / close animation ────────────────────────────
            float anim;
            if (closingAt > 0f)
            {
                float p = (now - closingAt) / CloseAnimDuration;
                if (p >= 1f) { base.Close(false); return; }
                anim = 1f - p; // 1 -> 0
            }
            else
            {
                anim = Mathf.Clamp01((now - openedAt) / OpenAnimDuration);
            }
            float eased = EaseOutCubic(anim);
            float alpha = eased;
            float scale = Mathf.Lerp(0.94f, 1f, eased);

            Matrix4x4 prevMat = GUI.matrix;
            Color prevColor = GUI.color;

            // Only touch GUI.matrix while the open/close animation is actually
            // running. At rest — which is when players click things — the board
            // draws under RimWorld's own matrix, untouched.
            bool animating = scale < 0.999f;

            try
            {
                if (animating)
                {
                    // Compose with the existing matrix instead of replacing it.
                    // RimWorld carries the player's UI scale in GUI.matrix, so
                    // overwriting it made rendering and hit-testing disagree at
                    // any scale other than 100%: the board drew normally but
                    // nothing could be clicked.
                    //
                    // The pivot must be absolute (local + every GUIClip group
                    // offset) for the same reason, matching the approach in
                    // Window_SkillTree.DrawDiamond.
                    Vector2 gOff = GUIUtility.GUIToScreenPoint(Vector2.zero);
                    Vector3 pivot = new Vector3(inRect.center.x + gOff.x,
                                                inRect.center.y + gOff.y, 0f);
                    GUI.matrix = prevMat
                               * Matrix4x4.TRS(pivot, Quaternion.identity, Vector3.one)
                               * Matrix4x4.Scale(new Vector3(scale, scale, 1f))
                               * Matrix4x4.Translate(-pivot);
                }

                // Alpha is safe to apply at any time — tint does not affect
                // hit-testing the way the transform does.
                if (alpha < 0.999f)
                    GUI.color = new Color(1f, 1f, 1f, alpha);

                DrawContent(inRect, dt);
            }
            finally
            {
                GUI.color = prevColor;
                GUI.matrix = prevMat;
            }
        }

        private void DrawContent(Rect inRect, float dt)
        {
            if (GuildQuestBoardTextures.Background != null)
                GUI.DrawTexture(inRect, GuildQuestBoardTextures.Background);

            var board = GuildQuestBoardWorldComponent.Get();
            if (board == null) { Close(); return; }

            DrawHeader(inRect, board, dt);
            DrawList(inRect, board, dt);
            DrawFooter(inRect);
        }

        // ────────────────────────────────────────────────────────
        // Header
        // ────────────────────────────────────────────────────────
        private void DrawHeader(Rect inRect, GuildQuestBoardWorldComponent board, float dt)
        {
            // Big guild crest at top-left.
            var crestRect = new Rect(inRect.x + HeaderPadX, inRect.y + HeaderPadY,
                                     HeaderIconSize, HeaderIconSize);
            if (GuildQuestBoardTextures.GuildIconBig != null)
                GUI.DrawTexture(crestRect, GuildQuestBoardTextures.GuildIconBig, ScaleMode.ScaleToFit);

            // Title.
            float textX = crestRect.xMax + 18f;
            var titleRect = new Rect(textX, inRect.y + HeaderPadY - 4f,
                                     inRect.width - textX - HeaderPadX - CloseSize - 24f, 42f);
            using (new TextBlock(GameFont.Medium, BodyText, TextAnchor.MiddleLeft))
            {
                Widgets.Label(titleRect, "GuildFaction_QuestBoard_Title".Translate());
            }

            // Subtitle.
            var subRect = new Rect(textX, titleRect.yMax - 2f, titleRect.width, 26f);
            int hours = Mathf.CeilToInt(board.TicksUntilNextRefresh / 2500f);
            using (new TextBlock(GameFont.Small, SubtleText, TextAnchor.UpperLeft))
            {
                Widgets.Label(subRect, "GuildFaction_QuestBoard_Subtitle".Translate(hours));
            }

            // Animated close button.
            var closeRect = new Rect(inRect.xMax - HeaderPadX - CloseSize,
                                     inRect.y + HeaderPadY + 4f, CloseSize, CloseSize);
            bool over = Mouse.IsOver(closeRect);
            closeBtnHover = Mathf.MoveTowards(closeBtnHover, over ? 1f : 0f, HoverLerpSpeed * dt);

            if (DrawAnimatedButton(closeRect, GuildQuestBoardTextures.CloseButton, closeBtnHover, hoverScale: 0.10f))
                Close(true);
        }

        // ────────────────────────────────────────────────────────
        // Quest list
        // ────────────────────────────────────────────────────────
        private void DrawList(Rect inRect, GuildQuestBoardWorldComponent board, float dt)
        {
            float listTop = inRect.y + HeaderH;
            float listBottom = inRect.yMax - FooterH;
            var outerRect = new Rect(inRect.x + RowPadX, listTop,
                                     inRect.width - RowPadX * 2f, listBottom - listTop);

            var entries = board.Entries;
            if (entries == null || entries.Count == 0)
            {
                using (new TextBlock(GameFont.Small, SubtleText, TextAnchor.MiddleCenter))
                {
                    Widgets.Label(outerRect, "GuildFaction_QuestBoard_Empty".Translate());
                }
                return;
            }

            float viewH = entries.Count * (RowH + RowGap);
            bool needsScroll = viewH > outerRect.height;
            Rect viewRect = needsScroll
                ? new Rect(0f, 0f, outerRect.width - 18f, viewH)
                : new Rect(0f, 0f, outerRect.width, viewH);

            if (needsScroll)
            {
                Widgets.BeginScrollView(outerRect, ref scrollPos, viewRect);
                float rowY = 0f;
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (entry == null) continue;
                    DrawEntry(new Rect(0f, rowY, viewRect.width, RowH), entry, i, dt);
                    rowY += RowH + RowGap;
                }
                Widgets.EndScrollView();
            }
            else
            {
                float rowY = outerRect.y;
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (entry == null) continue;
                    DrawEntry(new Rect(outerRect.x, rowY, outerRect.width, RowH), entry, i, dt);
                    rowY += RowH + RowGap;
                }
            }
        }

        private void DrawEntry(Rect rect, GuildQuestBoardEntry entry, int index, float dt)
        {
            int rowKey = entry.GetHashCode() ^ (index * 31);

            // Hover state — rows brighten and shift slightly when hovered.
            bool overRow = Mouse.IsOver(rect);
            rowHover.TryGetValue(rowKey, out float hover);
            hover = Mathf.MoveTowards(hover, overRow ? 1f : 0f, HoverLerpSpeed * dt);
            rowHover[rowKey] = hover;

            float xOffset = hover * 4f;
            Rect drawRect = new Rect(rect.x + xOffset, rect.y, rect.width, rect.height);

            // ── Row banner background ─────────────────────────
            if (GuildQuestBoardTextures.RowBanner != null)
            {
                Color prev = GUI.color;
                // Keep window alpha; brighten on hover.
                GUI.color = new Color(prev.r, prev.g, prev.b, prev.a) *
                            Color.Lerp(new Color(0.92f, 0.92f, 0.92f, 1f),
                                       new Color(1.00f, 1.00f, 1.00f, 1f), hover);
                GUI.DrawTexture(drawRect, GuildQuestBoardTextures.RowBanner, ScaleMode.StretchToFill);
                GUI.color = prev;
            }
            else
            {
                Widgets.DrawBoxSolid(drawRect, new Color(0.13f, 0.13f, 0.15f, 0.7f));
            }

            string rankColorHex = SafeRankColor(entry.rank);
            Color rankColor = ParseColor(rankColorHex);

            // ── Rank frame (left) ─────────────────────────────
            var frameRect = new Rect(drawRect.x + 18f,
                                     drawRect.y + (RowH - RankFrameSize) / 2f,
                                     RankFrameSize, RankFrameSize);
            if (GuildQuestBoardTextures.RankFrame != null)
                GUI.DrawTexture(frameRect, GuildQuestBoardTextures.RankFrame, ScaleMode.ScaleToFit);

            DrawBigRankLetter(frameRect, entry.RankSuffix, rankColor);

            // ── Title block (middle) ──────────────────────────
            float bodyX = frameRect.xMax + 18f;
            float bodyW = drawRect.xMax - bodyX - AcceptW - 28f;

            // Hunt icon + title.
            var huntIconRect = new Rect(bodyX, drawRect.y + 22f, HuntIconSize, HuntIconSize);
            if (GuildQuestBoardTextures.HuntIcon != null)
                GUI.DrawTexture(huntIconRect, GuildQuestBoardTextures.HuntIcon, ScaleMode.ScaleToFit);

            string targetLabel = entry.PawnKind?.LabelCap ?? "?";
            string title = "GuildFaction_QuestBoard_RowTitle".Translate(
                entry.QuestKindLabel,
                $"<color=#{rankColorHex}>{entry.RankSuffix}</color>",
                targetLabel);

            var titleRect = new Rect(huntIconRect.xMax + 10f, drawRect.y + 14f, bodyW - HuntIconSize - 10f, 32f);
            using (new TextBlock(GameFont.Medium, BodyText, TextAnchor.MiddleLeft))
            {
                Widgets.Label(titleRect, title);
            }

            // Short flavor description under the title.
            // Uses GameFont.Small (was Tiny) so the description scales the same way
            // as the rest of the row instead of becoming illegible on high-DPI / 4K
            // displays where vanilla also bumps up via UIScale.
            var descRect = new Rect(huntIconRect.xMax + 10f, titleRect.yMax + 2f,
                                    bodyW - HuntIconSize - 10f, 26f);
            using (new TextBlock(GameFont.Small, SubtleText, TextAnchor.MiddleLeft))
            {
                Widgets.Label(descRect, entry.ShortDescription);
            }

            // Reward row, with extra top padding so it doesn't crowd the description.
            float rewardY = descRect.yMax + 14f;
            float rewardX = bodyX;

            using (new TextBlock(GameFont.Small, SubtleText, TextAnchor.MiddleLeft))
            {
                var lbl = new Rect(rewardX, rewardY, 80f, 26f);
                Widgets.Label(lbl, "GuildFaction_QuestBoard_Reward".Translate());
                rewardX = lbl.xMax + 10f;
            }

            var xpIconRect = new Rect(rewardX, rewardY + 2f, SmallIconSize, SmallIconSize);
            if (GuildQuestBoardTextures.XpIcon != null)
                GUI.DrawTexture(xpIconRect, GuildQuestBoardTextures.XpIcon, ScaleMode.ScaleToFit);
            using (new TextBlock(GameFont.Small, BodyText, TextAnchor.MiddleLeft))
            {
                var lbl = new Rect(xpIconRect.xMax + 6f, rewardY, 110f, 26f);
                Widgets.Label(lbl,
                    "GuildFaction_QuestBoard_RewardXP".Translate(
                        Mathf.RoundToInt(entry.xpReward).ToString("N0")));
                rewardX = lbl.xMax + 16f;
            }

            var silverIconRect = new Rect(rewardX, rewardY + 2f, SmallIconSize, SmallIconSize);
            if (GuildQuestBoardTextures.SilverIcon != null)
                GUI.DrawTexture(silverIconRect, GuildQuestBoardTextures.SilverIcon, ScaleMode.ScaleToFit);
            using (new TextBlock(GameFont.Small, BodyText, TextAnchor.MiddleLeft))
            {
                var lbl = new Rect(silverIconRect.xMax + 6f, rewardY, 130f, 26f);
                Widgets.Label(lbl,
                    "GuildFaction_QuestBoard_RewardSilver".Translate(
                        Mathf.RoundToInt(entry.silverReward).ToString("N0")));
            }

            // ── Accept button ─────────────────────────────────
            var btnRect = new Rect(drawRect.xMax - AcceptW - 18f,
                                   drawRect.y + (RowH - AcceptH) / 2f,
                                   AcceptW, AcceptH);
            acceptHover.TryGetValue(rowKey, out float btnHover);
            bool overBtn = Mouse.IsOver(btnRect);
            btnHover = Mathf.MoveTowards(btnHover, overBtn ? 1f : 0f, HoverLerpSpeed * dt);
            acceptHover[rowKey] = btnHover;

            if (DrawAnimatedButton(btnRect, GuildQuestBoardTextures.AcceptButton, btnHover, hoverScale: 0.05f,
                                   label: "GuildFaction_QuestBoard_Accept".Translate(),
                                   labelColor: new Color(0.20f, 0.18f, 0.12f)))
                AcceptEntry(entry);
        }

        // ────────────────────────────────────────────────────────
        // Footer
        // ────────────────────────────────────────────────────────
        private void DrawFooter(Rect inRect)
        {
            float y = inRect.yMax - FooterH + (FooterH - FooterIconSize) / 2f;
            var iconRect = new Rect(inRect.x + HeaderPadX, y, FooterIconSize, FooterIconSize);
            if (GuildQuestBoardTextures.GuildIcon != null)
                GUI.DrawTexture(iconRect, GuildQuestBoardTextures.GuildIcon, ScaleMode.ScaleToFit);

            var textRect = new Rect(iconRect.xMax + 12f, inRect.yMax - FooterH,
                                    inRect.width - iconRect.xMax - HeaderPadX - 12f, FooterH);
            using (new TextBlock(GameFont.Small, SubtleText, TextAnchor.MiddleLeft))
            {
                Widgets.Label(textRect, "GuildFaction_QuestBoard_Footer".Translate());
            }
        }

        // ────────────────────────────────────────────────────────
        // Helpers
        // ────────────────────────────────────────────────────────
        private static bool DrawAnimatedButton(Rect rect, Texture2D tex, float hover, float hoverScale,
                                                string label = null, Color? labelColor = null)
        {
            Rect drawRect = rect;
            if (hover > 0f)
            {
                float dx = rect.width  * hoverScale * hover * 0.5f;
                float dy = rect.height * hoverScale * hover * 0.5f;
                drawRect = new Rect(rect.x - dx, rect.y - dy,
                                    rect.width + dx * 2f, rect.height + dy * 2f);
            }

            if (tex != null)
            {
                Color prev = GUI.color;
                GUI.color = new Color(prev.r, prev.g, prev.b, prev.a) *
                            Color.Lerp(new Color(0.92f, 0.92f, 0.92f, 1f),
                                       new Color(1.00f, 1.00f, 1.00f, 1f), hover);
                GUI.DrawTexture(drawRect, tex, ScaleMode.ScaleToFit);
                GUI.color = prev;
            }
            else
            {
                Widgets.DrawBoxSolid(drawRect, new Color(0.2f, 0.2f, 0.22f));
                if (Mouse.IsOver(rect)) Widgets.DrawHighlight(rect);
            }

            if (!string.IsNullOrEmpty(label))
            {
                using (new TextBlock(GameFont.Small,
                                     labelColor ?? new Color(0.22f, 0.20f, 0.14f),
                                     TextAnchor.MiddleCenter))
                {
                    Widgets.Label(drawRect, label);
                }
            }

            return Widgets.ButtonInvisible(rect);
        }

        private static void DrawBigRankLetter(Rect frameRect, string letter, Color color)
        {
            int size = letter == null ? 56
                       : letter.Length >= 3 ? 38
                       : letter.Length == 2 ? 46
                       : 60;

            var style = new GUIStyle(Text.CurFontStyle)
            {
                fontSize = size,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                normal  = { textColor = color },
                hover   = { textColor = color },
                active  = { textColor = color },
                focused = { textColor = color },
            };

            var prevColor = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, prevColor.a);
            GUI.Label(frameRect, letter ?? string.Empty, style);
            GUI.color = prevColor;
        }

        private static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static Color ParseColor(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            if (hex.StartsWith("#")) hex = hex.Substring(1);
            if (hex.Length != 6) return Color.white;
            byte r = byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber);
            byte g = byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber);
            byte b = byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber);
            return new Color(r / 255f, g / 255f, b / 255f);
        }

        private static string SafeRankColor(QuestRank rank)
        {
            string color = IncidentWorker_IsekaiHunt.GetRankColor(rank);
            if (string.IsNullOrEmpty(color)) return "FFFFFF";
            return color.StartsWith("#") ? color.Substring(1) : color;
        }

        // Harmony-patched by Isekai Creatures (board injection). Never inlined, so the patch always runs:
        // RimWorld 1.7's runtime only guarantees that for the game's own methods.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AcceptEntry(GuildQuestBoardEntry entry)
        {
            if (entry == null) return;

            Map map = Find.Maps?.FirstOrDefault(m => m != null && m.IsPlayerHome
                && m.mapPawns?.FreeColonistsSpawnedCount > 0);
            if (map == null)
            {
                Messages.Message("GuildFaction_QuestBoard_NoMap".Translate(),
                    MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            var kind = entry.PawnKind;
            if (kind == null)
            {
                Messages.Message("GuildFaction_QuestBoard_KindMissing".Translate(),
                    MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            try
            {
                IncidentWorker_IsekaiHunt.CreateHuntQuest(
                    kind, entry.rank, entry.xpReward, entry.silverReward, map, entry.isBounty);

                Messages.Message("GuildFaction_QuestBoard_Posted".Translate(
                    entry.QuestKindLabel, entry.RankSuffix),
                    MessageTypeDefOf.PositiveEvent, historical: false);

                GuildQuestBoardWorldComponent.Get()?.RemoveEntry(entry);
            }
            catch (System.Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Quest board accept failed: {ex.Message}");
                Messages.Message("GuildFaction_QuestBoard_Failed".Translate(),
                    MessageTypeDefOf.NegativeEvent, historical: false);
            }
        }

        private struct TextBlock : System.IDisposable
        {
            private readonly GameFont prevFont;
            private readonly TextAnchor prevAnchor;
            private readonly Color prevColor;

            public TextBlock(GameFont font, Color color, TextAnchor anchor)
            {
                prevFont = Text.Font;
                prevAnchor = Text.Anchor;
                prevColor = GUI.color;
                Text.Font = font;
                Text.Anchor = anchor;
                // Preserve current alpha (used by the open/close fade) but
                // replace the RGB so localized colors still show.
                GUI.color = new Color(color.r, color.g, color.b, prevColor.a);
            }

            public void Dispose()
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }
    }
}
