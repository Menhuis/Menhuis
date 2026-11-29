using DayCounter.Dialogs;
using DayCounter.Utils;
using System;
using UnityEngine;
using Verse;

namespace DayCounter
{
    public class DaySettings : ModSettings
    {
        private bool m_Written = true;
        public bool ConsumeWritten
        {
            get
            {
                if (m_Written)
                {
                    m_Written = false;
                    return true;
                }

                return false;
            }
        }

        #region Header

        public bool Enabled = DayDefault.Enabled;
        public bool ScreenshotMode = DayDefault.ScreenshotMode;

        #endregion

        #region Appearance Section

        bool m_AppearanceSection = true;

        public bool OriginUpRight = DayDefault.OriginUpRight;
        public bool Animation = DayDefault.Animation;
        public bool Highlight = DayDefault.Highlight;

        private Vector2 m_Offset = DayDefault.Offset;
        public Vector2 FinalOffset(float width = 0f)
        {
            if (!OriginUpRight)
                return m_Offset;

            return new(UI.screenWidth - width - m_Offset.x, m_Offset.y);
        }

        public float Scale = DayDefault.Scale;

        #endregion

        #region Text Section

        bool m_TextSection = true;

        public string CustomText = DayDefault.CustomText;

        public float TextGap = DayDefault.TextGap;

        public bool JoinTextStyle = DayDefault.JoinTextStyle;

        private bool m_CustomTextSection = false;
        public DayTextStyle CustomTextStyle = DayDefault.CustomTextStyle;

        private bool m_DayCounterTextSection = false;
        public DayTextStyle m_DayCounterTextStyle = DayDefault.DayCounterTextStyle;
        public DayTextStyle DayCounterTextStyle => !JoinTextStyle ? m_DayCounterTextStyle : CustomTextStyle;

        #endregion

        #region Buffers

        private string m_OffsetXBuffer;
        private string m_OffsetYBuffer;

        #endregion

        private Vector2 m_ScrollPosition = Vector2.zero;
        private float m_CachedScrollViewHeight = 0f;

        public void DoWindowContents(Rect canva)
        {
            canva = canva.LeftPart(0.95f);
            canva = canva.MiddlePart(1f, 0.95f);

            Listing_Standard listing = new() { maxOneColumn = true };
            listing.Begin(canva);

            try
            {
                ShowHeader(listing);
                float headerHeight = listing.CurHeight;

                listing.End();

                Rect outRect = new(canva.x, canva.y + headerHeight, canva.width, canva.height - headerHeight);
                Rect viewRect = new(0f, 0f, outRect.width - 32f, Mathf.Max(outRect.height, m_CachedScrollViewHeight));
                Widgets.BeginScrollView(outRect, ref m_ScrollPosition, viewRect);

                listing.Begin(viewRect);

                if (listing.SectionButton(DayData.Section_Appearance, ref m_AppearanceSection))
                    listing.Indented(() => ShowAppearanceSection(listing));

                if (listing.SectionButton(DayData.Section_Text, ref m_TextSection))
                    listing.Indented(() => ShowTextSection(listing));

            }
            catch (Exception exception)
            {
                Log.Error($"Exception catched into DaySettings.DoWindowContents(canva: {canva})\nException: {exception}");
            }
            finally
            {
                m_CachedScrollViewHeight = listing.CurHeight;

                listing.End();

                Widgets.EndScrollView();
            }
        }

        private void ShowHeader(Listing_Standard listing)
        {
            listing.CheckboxLabeled(DayData.Label_TextEnabled, ref Enabled);
            listing.CheckboxLabeled(DayData.Label_ScreenshotMode, ref ScreenshotMode, DayData.Tooltip_ScreenshotMode);
        }

        private void ShowAppearanceSection(Listing_Standard listing)
        {
            listing.CheckboxLabeled(DayData.Label_TextOriginUpRight, ref OriginUpRight);
            listing.CheckboxLabeled(DayData.Label_TextAnimation, ref Animation);
            listing.CheckboxLabeled(DayData.Label_Highlight, ref Highlight);

            listing.Gap();

            listing.LabeledTextFieldNumeric($"{DayData.Label_TextOffset} X", ref m_Offset.x, ref m_OffsetXBuffer, -UI.screenWidth, UI.screenWidth, 0.9f);
            m_Offset.x = Mathf.CeilToInt(listing.SliderLabeled($"{DayData.Label_TextOffset} X ({m_Offset.x} px)", m_Offset.x, 0f, UI.screenWidth));

            listing.Gap();

            listing.LabeledTextFieldNumeric($"{DayData.Label_TextOffset} Y", ref m_Offset.y, ref m_OffsetYBuffer, -UI.screenHeight, UI.screenHeight, 0.9f);
            m_Offset.y = Mathf.CeilToInt(listing.SliderLabeled($"{DayData.Label_TextOffset} Y ({m_Offset.y} px)", m_Offset.y, 0f, UI.screenHeight));

            listing.Gap();

            Scale = SettingsHelper.SnapToStep(listing.SliderLabeled($"{DayData.Label_TextScale} ({Scale.ToStringPercent()})", Scale, 0.25f, 4f), 0.25f);
        }

        private void ShowTextSection(Listing_Standard listing)
        {
            listing.LabeledTextEntry(DayData.Label_CustomText, ref CustomText, 0.5f);

            listing.Gap();

            TextGap = SettingsHelper.SnapToStep(listing.SliderLabeled($"{DayData.Label_TextGap} ({TextGap} px)", TextGap, 0f, 50f), 1f);

            listing.Gap();

            listing.CheckboxLabeled(DayData.Label_JoinTextStyle, ref JoinTextStyle);

            listing.Gap();

            if (JoinTextStyle)
            {
                CustomTextStyle.DoContents(listing, Scale);
                return;
            }

            if (listing.SectionButton(DayData.Section_CustomText, ref m_CustomTextSection))
                listing.Indented(() => CustomTextStyle.DoContents(listing, Scale), 32f);

            if (listing.SectionButton(DayData.Section_DayCounterText, ref m_DayCounterTextSection))
                listing.Indented(() => m_DayCounterTextStyle.DoContents(listing, Scale), 32f);
        }

        public override void ExposeData()
        {
            #region Header

            Scribe_Values.Look(ref Enabled, "Enabled", DayDefault.Enabled);
            Scribe_Values.Look(ref ScreenshotMode, "ScreenshotMode", DayDefault.ScreenshotMode);

            #endregion

            #region Appearance Section

            Scribe_Values.Look(ref OriginUpRight, "OriginUpRight", DayDefault.OriginUpRight);
            Scribe_Values.Look(ref Animation, "Animation", DayDefault.Animation);
            Scribe_Values.Look(ref Highlight, "Highlight", DayDefault.Highlight);

            Scribe_Values.Look(ref m_Offset, "Offset", DayDefault.Offset);
            Scribe_Values.Look(ref Scale, "Scale", DayDefault.Scale);

            #endregion

            #region Text Section

            Scribe_Values.Look(ref CustomText, "CustomText", DayDefault.CustomText);
            Scribe_Values.Look(ref TextGap, "TextGap", DayDefault.TextGap);

            Scribe_Values.Look(ref JoinTextStyle, "JoinTextStyle", DayDefault.JoinTextStyle);
            Scribe_Deep.Look(ref CustomTextStyle, "CustomTextStyle");
            Scribe_Deep.Look(ref m_DayCounterTextStyle, "DayCounterTextStyle");

            if (Scribe.mode == LoadSaveMode.PostLoadInit || Scribe.mode == LoadSaveMode.LoadingVars)
            {
                CustomTextStyle ??= DayDefault.CustomTextStyle;
                m_DayCounterTextStyle ??= DayDefault.DayCounterTextStyle;
            }

            #endregion

            base.ExposeData();
        }

        public void UpdateFontFamily()
        {
            CustomTextStyle.UpdateFontFamily();
            CustomTextStyle.ApplyToGUIStyle(Scale);

            if (JoinTextStyle)
            {
                m_DayCounterTextStyle.UpdateFontFamily();
                m_DayCounterTextStyle.ApplyToGUIStyle(Scale);
            }
        }

        public void WriteSettings()
        {
            m_Written = true;

            UpdateFontFamily();
        }
    }
}
