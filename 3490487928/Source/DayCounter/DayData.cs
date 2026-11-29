using Verse;

namespace DayCounter
{
    [StaticConstructorOnStartup]
    public static class DayData
    {
        public static string ModName => "Day Counter";

        #region Settings

        #region Header

        public static string Label_TextEnabled => "Enabled";
        public static string Label_StartAtZero => "Start at Zero";

        public static string Label_ScreenshotMode => "Screenshot Mode";
        public static string Tooltip_ScreenshotMode => "If enabled, during Screenshot Mode, the text will be visible.";

        #endregion

        #region Appearance Section

        public static string Section_Appearance => "Appearance";

        public static string Label_TextOriginUpRight => "Origin Up-Right";
        public static string Label_TextAnimation => "Text Animation";
        public static string Label_Highlight => "Highlight";

        public static string Label_TextOffset => "Text Offset";
        public static string Label_TextScale => "Text Scale";

        #endregion

        #region Text Section

        public static string Section_Text => "Text";

        public static string Label_CustomText => "Custom Text";

        public static string Label_TextGap => "Gap between Texts";

        public static string Label_JoinTextStyle => "Join Text Style";

        public static string Section_CustomText => "Custom Text";
        public static string Section_DayCounterText => "Day Counter Text";

        public static string Label_FontFamily => "Choose Font Family";
        public static string Label_DefaultFont => "Default Game Font";

        public static string Label_Search => "Search";

        public static string Label_FontSize => "Font Size";
        public static string Label_OutlineThickness => "Outline Thickness";

        public static string Label_Bold => "Bold";
        public static string Label_Italic => "Italic";

        public static string Label_FillColor => "Fill Color";
        public static string Label_OutlineColor => "Outline Color";

        public static string Label_Alpha => "Alpha";

        #endregion

        #endregion
    }
}
