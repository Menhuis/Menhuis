using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.UI
{
    /// <summary>
    /// The mod's display face, Americaine Condensed, loaded as a glyph atlas.
    ///
    /// A RimWorld player build cannot be handed a font file at all, which is why this is an
    /// atlas baked offline rather than a Unity Font. See <see cref="BitmapFont"/> for the
    /// routes that were tried and why each fails.
    ///
    /// Only the Display face is loaded here. The addon also bakes a Body face for its
    /// description lines; the status-tab banner sets a single short title and everything
    /// around it is already RimWorld's own font, so there is nothing for a second atlas to do.
    ///
    /// Anything that fails to load falls back to RimWorld's font. The banner lays out
    /// identically either way, so a missing atlas costs the typeface and nothing else.
    /// </summary>
    public static class IsekaiFonts
    {
        private const string DisplayAtlas = "Display";

        private static ITextFace display;
        private static ITextFace fallback;
        private static bool initialized;

        /// <summary>Styles cached per (font, size, anchor); rebuilding one per frame allocates for nothing.</summary>
        private static readonly Dictionary<int, GUIStyle> styleCache = new Dictionary<int, GUIStyle>();

        public static ITextFace Display { get { EnsureInit(); return display; } }
        public static ITextFace Fallback { get { EnsureInit(); return fallback; } }

        /// <summary>False means the banner is drawing in RimWorld's font rather than Americaine.</summary>
        public static bool CustomFontActive => Display is BitmapTextFace;

        private static void EnsureInit()
        {
            if (initialized) return;
            initialized = true;

            fallback = new GuiTextFace(Text.fontStyles[(int)GameFont.Medium].font);

            string dir = FontDirectory();
            if (dir == null)
            {
                Log.Warning("[Isekai Leveling] Could not locate the mod's Fonts folder; " +
                            "titles will draw in RimWorld's default font.");
                display = fallback;
                return;
            }

            BitmapFont font = BitmapFont.Load(dir, DisplayAtlas);
            display = font != null && font.Valid ? (ITextFace)new BitmapTextFace(font) : fallback;
        }

        /// <summary>
        /// A cached, padding-free GUIStyle at a pixel size, used only by the fallback face.
        ///
        /// Built from scratch rather than cloned from Verse.Text.fontStyles on purpose: those
        /// carry RimWorld's own padding, wrapping and rich-text settings, and mutating them
        /// would restyle every label in the game, other mods' included.
        ///
        /// Cached per (font, size, anchor) because rebuilding one per frame allocates for
        /// nothing.
        /// </summary>
        public static GUIStyle Style(Font font, int pixelSize, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            int key = (font != null ? font.GetHashCode() : 0) * 397 ^ pixelSize * 31 ^ (int)anchor << 20;
            if (styleCache.TryGetValue(key, out GUIStyle cached))
                return cached;

            var style = new GUIStyle
            {
                font = font ?? Text.fontStyles[(int)GameFont.Medium].font,
                fontSize = pixelSize,
                alignment = anchor,
                wordWrap = false,
                richText = false,
                // Pieces are placed by measurement, so padding or clipping of our own would
                // fight the layout instead of helping it.
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                border = new RectOffset(0, 0, 0, 0),
                overflow = new RectOffset(0, 0, 0, 0),
                contentOffset = Vector2.zero,
            };
            style.normal.textColor = Color.white;

            styleCache[key] = style;
            return style;
        }

        private static string FontDirectory()
        {
            ModContentPack content = LoadedModManager.GetMod<IsekaiMod>()?.Content;
            if (content == null) return null;
            string dir = Path.Combine(content.RootDir, "Fonts");
            return Directory.Exists(dir) ? dir : null;
        }
    }
}
