using DayCounter.Dialogs;
using DayCounter.Utils;
using System;
using System.Text.RegularExpressions;
using UnityEngine;
using Verse;

namespace DayCounter
{
    public class DayTextStyle : IExposable
    {
        public GUIStyle TextGUIStyle = new(Text.CurFontStyle);

        public string FontFamilyName = "";
        public int FontSize = 40;
        public float OutlineThickness = 1f;

        public bool Bold = true;
        public bool Italic = false;

        public Color TextColor = Color.white;
        public Color OutlineColor = Color.black;

        public float Alpha = 1f;

        private static readonly Regex WholeColorTagRegex = new(@"</?color[^<>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public DayTextStyle()
        {
            TextGUIStyle.alignment = TextAnchor.MiddleRight;
            TextGUIStyle.font = null;

            TextGUIStyle.richText = true;
        }

        public DayTextStyle(int fontSize, bool bold, bool italic, float outlineThickness = 1f)
        {
            TextGUIStyle.alignment = TextAnchor.MiddleRight;
            TextGUIStyle.font = null;

            TextGUIStyle.richText = true;

            FontSize = fontSize;
            Bold = bold;
            Italic = italic;

            OutlineThickness = outlineThickness;
        }

        public void DoContents(Listing_Standard listing, float scale)
        {
            try
            {
                if (listing.ButtonText($"{DayData.Label_FontFamily} ({FontFamilyName.Fallback(DayData.Label_DefaultFont)})"))
                    Find.WindowStack.Add(new Dialog_ChooseFontFamily(font => FontFamilyName = font != DayData.Label_DefaultFont ? font : "", FontFamilyName));

                FontSize = Mathf.CeilToInt(listing.SliderLabeled($"{DayData.Label_FontSize} ({FontSize})", FontSize, 0f, 256f, 0.35f));
                OutlineThickness = SettingsHelper.SnapToStep(listing.SliderLabeled($"{DayData.Label_OutlineThickness} ({OutlineThickness})", OutlineThickness, 0f, 3f, 0.35f), 0.25f);

                listing.CheckboxLabeled(DayData.Label_Bold, ref Bold);
                listing.CheckboxLabeled(DayData.Label_Italic, ref Italic);

                listing.LabeledRadioColorPresets(ref TextColor, DayData.Label_FillColor);
                listing.LabeledRadioColorPresets(ref OutlineColor, DayData.Label_OutlineColor);

                Alpha = SettingsHelper.SnapToStep(listing.SliderLabeled($"{DayData.Label_Alpha} ({Alpha})", Alpha, 0f, 1f, 0.35f), 0.05f);

                ApplyToGUIStyle(scale);
            }
            catch (Exception exception)
            {
                Log.Error($"[DayCounter] Exception catched into DayTextStyle.DoContents(listing: {listing})\nException: {exception}");
            }
        }

        public void Draw(Rect rect, string text, float scale)
        {
            if (OutlineThickness > 0f)
                DrawOutline(rect, text, scale);

            Color defaultColor = GUI.color;
            GUI.color = TextColor.WithAlpha(Alpha);

            GUI.Label(rect, text, TextGUIStyle);

            GUI.color = defaultColor;
        }

        private void DrawOutline(Rect rect, string text, float scale)
        {
            float scaledOutlineThickness = OutlineThickness * scale;
            string outlineText = WholeColorTagRegex.Replace(text, "");

            Color defaultColor = GUI.color;
            GUI.color = OutlineColor.WithAlpha(Alpha);

            float step = scaledOutlineThickness / 5f;
            for (float x = -scaledOutlineThickness; x <= scaledOutlineThickness; x += step)
            {
                for (float y = -scaledOutlineThickness; y <= scaledOutlineThickness; y += step)
                {
                    Vector2 offset = new(x, y);
                    GUI.Label(new Rect(rect.position + offset, rect.size), outlineText, TextGUIStyle);
                }
            }

            GUI.color = defaultColor;
        }

        public void ApplyToGUIStyle(float scale)
        {
            if (TextGUIStyle == null)
                return;

            TextGUIStyle.fontSize = Mathf.CeilToInt(FontSize * scale);
            TextGUIStyle.normal.textColor = TextColor;
            TextGUIStyle.fontStyle = SettingsHelper.MapFontStyle(Bold, Italic);
        }

        public void UpdateFontFamily()
        {
            if (TextGUIStyle == null)
                return;

            try
            {
                if (TextGUIStyle.font != null)
                    UnityEngine.Object.Destroy(TextGUIStyle.font);

                if (FontFamilyName.NullOrEmpty())
                {
                    TextGUIStyle.font = null;
                    return;
                }

                TextGUIStyle.font = Font.CreateDynamicFontFromOSFont(FontFamilyName, 16);
            }
            catch (Exception exception)
            {
                Log.Error($"[DayCounter] DayTextStyle.UpdateFontFamily() Failed!\nFontFamilyName: '{FontFamilyName}'\nException: {exception}");
            }
        }

        public void ExposeData()
        {
            TextGUIStyle ??= new GUIStyle(Text.CurFontStyle);

            Scribe_Values.Look(ref FontFamilyName, "FontFamilyName", "");
            Scribe_Values.Look(ref FontSize, "FontSize", 40);

            Scribe_Values.Look(ref Bold, "Bold", false);
            Scribe_Values.Look(ref Italic, "Italic", false);
            Scribe_Values.Look(ref OutlineThickness, "OutlineThickness", 1f);

            Scribe_Values.Look(ref TextColor, "TextColor", Color.white);
            Scribe_Values.Look(ref OutlineColor, "OutlineColor", Color.black);

            Scribe_Values.Look(ref Alpha, "Alpha", 1f);
        }
    }
}
