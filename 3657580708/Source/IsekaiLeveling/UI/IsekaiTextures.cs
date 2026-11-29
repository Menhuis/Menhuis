using UnityEngine;
using Verse;

namespace IsekaiLeveling.UI
{
    /// <summary>
    /// Loads and caches custom UI textures for the Isekai tab
    /// </summary>
    [StaticConstructorOnStartup]
    public static class IsekaiTextures
    {
        // Main UI elements
        public static readonly Texture2D BackgroundTab;
        public static readonly Texture2D PawnDisplay;
        public static readonly Texture2D PrimaryButton;
        public static readonly Texture2D SecondaryButton;
        public static readonly Texture2D SecondaryButton2;
        public static readonly Texture2D ConstellationButton;
        public static readonly Texture2D StatTab;
        /// <summary>Aura mode selector at the foot of the stat panel. Authored 543x78,
        /// the same native width as StatTab, so it lines up at the panel's own scale.</summary>
        public static readonly Texture2D AuraDropdown;
        /// <summary>Title ribbon above the pawn frame. 215x122, opaque body on rows 21-100.</summary>
        public static readonly Texture2D TitleBanner;
        /// <summary>128x128 sparkle riding the ribbon's top and bottom edges.</summary>
        public static readonly Texture2D TitleSparkle;
        /// <summary>Dev shortcut into the Character Forge from the status tab.</summary>
        public static readonly Texture2D ForgeHammer;

        static IsekaiTextures()
        {
            // Load textures from mod folder
            BackgroundTab = ContentFinder<Texture2D>.Get("UI/backgroundtab", false);
            PawnDisplay = ContentFinder<Texture2D>.Get("UI/pawndisplay", false);
            PrimaryButton = ContentFinder<Texture2D>.Get("UI/primarybutton(dashboard)", false);
            SecondaryButton = ContentFinder<Texture2D>.Get("UI/secondarybutton(wallet)", false);
            SecondaryButton2 = ContentFinder<Texture2D>.Get("UI/secondarybutton2(wallet)", false);
            ConstellationButton = ContentFinder<Texture2D>.Get("UI/secondarybutton(constellation)", false);
            StatTab = ContentFinder<Texture2D>.Get("UI/stattab(emptyspace)", false);
            AuraDropdown = ContentFinder<Texture2D>.Get("UI/aura_dropdown", false);
            TitleBanner = ContentFinder<Texture2D>.Get("UI/Title_Banner", false);
            TitleSparkle = ContentFinder<Texture2D>.Get("UI/Title_Sparkle", false);
            ForgeHammer = ContentFinder<Texture2D>.Get("UI/forge_hammer", false);
            
            // Log loaded status
            // Texture loading verified silently
        }
    }
}
