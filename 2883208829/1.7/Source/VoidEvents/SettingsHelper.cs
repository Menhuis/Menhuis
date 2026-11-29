using UnityEngine;
using Verse;

namespace VoidEvents
{
    internal static class SettingsHelper
    {
        public static void SliderLabeled(this Listing_Standard ls, string label, ref int val, string format, float min = 0f, float max = 100f, string tooltip = null)
        {
            float value = val;
            ls.SliderLabeled(label, ref value, format, min, max, tooltip);
            val = (int)value;
        }

        public static void SliderLabeled(this Listing_Standard ls, string label, ref float val, string format, float min = 0f, float max = 1f, string tooltip = null)
        {
            Rect rect = ls.GetRect(Text.LineHeight);
            Rect labelRect = rect.LeftPart(0.7f).Rounded();
            Rect sliderRect = rect.RightPart(0.3f).Rounded().LeftPart(0.67f).Rounded();
            Rect valueRect = rect.RightPart(0.1f).Rounded();
            TextAnchor anchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, label);
            val = Widgets.HorizontalSlider(sliderRect, val, min, max, true, null, null, null, -1f);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(valueRect, string.Format(format, val));
            if (!tooltip.NullOrEmpty())
            {
                TooltipHandler.TipRegion(rect, tooltip);
            }
            Text.Anchor = anchor;
            ls.Gap(ls.verticalSpacing);
        }
    }
}
