using System.Collections.Generic;
using UnityEngine;
using RimWorld;
using Verse;
using Verse.Sound;

namespace GrazeUp
{
    public static class GrazeUpSettingsHelper
    {
        public static void TextBlock(
            this Listing_Standard listing,
            string text
        ) {
            Rect rect = listing.GetRect(Text.LineHeight);
            TextAnchor anchor = Text.Anchor;

            Widgets.TextArea(rect, text, true);

            Text.Anchor = anchor;
            listing.Gap(listing.verticalSpacing);
        }

        public static void SliderLabeled(
            this Listing_Standard listing,
            string label,
            ref float val,
            string tooltip,
            float min,
            float max,
            string valFormatted
        ) {
            Rect rect = listing.GetRect(Text.LineHeight);
            TextAnchor anchor = Text.Anchor;

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(rect.LeftPart(0.5f), label.Translate());

            val = Widgets.HorizontalSlider(rect.RightPart(0.5f).LeftPart(0.8f), val, min, max, true);

            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(rect.RightPart(0.1f), valFormatted);

            if (!tooltip.NullOrEmpty()) {
                TooltipHandler.TipRegion(rect, tooltip.Translate());
            }

            Text.Anchor = anchor;
            listing.Gap(listing.verticalSpacing);
        }

        public static void CheckboxList(
            this Listing_Standard listing,
            string label,
            ref List<string> ticked,
            string tooltip,
            Dictionary<string, string> options,
            int itemsPerLine = 3
        ) {
            Rect rect = listing.GetRect(Text.LineHeight);
            TextAnchor anchor = Text.Anchor;

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(rect.LeftPart(0.5f), label.Translate());

            if (!tooltip.NullOrEmpty()) {
                Text.Anchor = TextAnchor.MiddleRight;
                TooltipHandler.TipRegion(rect, tooltip.Translate());
            }

            listing.Gap(listing.verticalSpacing);

            Dictionary<string, bool> lookup = new Dictionary<string, bool>();
            foreach (var item in ticked) {
                lookup.Add(item, true);
            }
            ticked.Clear();

            Text.Anchor = TextAnchor.MiddleLeft;

            int i = 0;
            Rect lineRect = listing.GetRect(Text.LineHeight);
            foreach (var option in options)
            {
                int offset = i++ % 3;

                bool checkOn = false;
                lookup.TryGetValue(option.Key, out checkOn);
                if (Checkbox(lineRect, offset, itemsPerLine, checkOn, option.Value)) {
                    ticked.Add(option.Key);
                }

                if (offset + 1 == itemsPerLine) {
                    listing.Gap(listing.verticalSpacing);
                    lineRect = listing.GetRect(Text.LineHeight);
                }
            }

            Text.Anchor = anchor;
        }

        private static bool Checkbox(
            Rect lineRect,
            int offset,
            int itemsPerLine,
            bool checkOn,
            string label
        ) {
            Rect rect = lineRect.LeftPart(1f / itemsPerLine);
            rect.x += rect.width * offset;

            if (Widgets.ButtonInvisible(rect, false)) {
                checkOn = !checkOn;
                if (checkOn) {
                    SoundDefOf.Checkbox_TurnedOn.PlayOneShotOnCamera(null);
                } else {
                    SoundDefOf.Checkbox_TurnedOff.PlayOneShotOnCamera(null);
                }
            }

            GUI.Label(rect.RightPartPixels(rect.width - 36f), label, Text.CurFontStyle);
            if (checkOn) {
                GUI.DrawTexture(rect.LeftPartPixels(rect.height), Widgets.CheckboxOnTex);
            } else {
                GUI.DrawTexture(rect.LeftPartPixels(rect.height), Widgets.CheckboxOffTex);
            }

            return checkOn;
        }
    }
}
