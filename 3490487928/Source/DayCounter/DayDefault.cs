using UnityEngine;
using Verse;

namespace DayCounter
{
    [StaticConstructorOnStartup]
    public static class DayDefault
    {
        #region Settings

        #region Header

        public static bool Enabled => true;
        public static bool ScreenshotMode => true;

        #endregion

        #region Appearance Section

        public static bool OriginUpRight => true;
        public static bool Animation => true;
        public static bool Highlight => false;

        public static Vector2 Offset => new(0f, -10f);
        public static float Scale => 1.5f;

        #endregion

        #region Text Section

        public static string CustomText => "DAY ";
        public static float TextGap => 0f;
        public static bool JoinTextStyle => true;

        public static DayTextStyle CustomTextStyle => new();
        public static DayTextStyle DayCounterTextStyle => new();

        #endregion

        #endregion
    }
}
