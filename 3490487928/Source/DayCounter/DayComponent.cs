using RimWorld;
using UnityEngine;
using Verse;

namespace DayCounter
{
    public class DayComponent(Game game) : GameComponent()
    {
        private readonly Game m_Game = game;

        private int m_CurrentDayDisplay = -1;
        private int m_PreviousDay = -2;

        private const float AnimationDuration = 0.5f;
        private float m_AnimationTime = AnimationDuration;

        private const float DelayDuration = 1f;
        private float m_DelayTime = DelayDuration;

        private Vector2 m_CachedCustomSize;
        private Vector2 m_CachedDayCounterSize;

        public override void GameComponentUpdate()
        {
            base.GameComponentUpdate();

            var settings = DayMod.Settings;
            if (!settings.Enabled)
                return;

            if (settings.ConsumeWritten)
                UpdateCachedSize(settings);

            int currentDay = GenDate.DaysPassed;
            if (m_CurrentDayDisplay == -1)
            {
                m_CurrentDayDisplay = currentDay;
                m_PreviousDay = currentDay;

                settings.UpdateFontFamily();
                UpdateCachedSize(settings);
                return;
            }

            if (currentDay != m_CurrentDayDisplay)
            {
                if (settings.Animation)
                {
                    if (m_DelayTime >= DelayDuration && m_AnimationTime >= AnimationDuration)
                        m_DelayTime = 0f;
                }
                else
                {
                    m_CurrentDayDisplay = currentDay;
                    m_PreviousDay = currentDay;
                    UpdateCachedSize(settings);
                }
            }

            if (m_DelayTime < DelayDuration)
            {
                m_DelayTime += Time.deltaTime;
                if (m_DelayTime >= DelayDuration)
                {
                    m_PreviousDay = m_CurrentDayDisplay;
                    m_CurrentDayDisplay = currentDay;
                    UpdateCachedSize(settings);

                    m_AnimationTime = 0f;
                }

                return;
            }

            if (m_AnimationTime < AnimationDuration)
                m_AnimationTime += Time.deltaTime;
        }

        public override void GameComponentOnGUI()
        {
            base.GameComponentOnGUI();

            var settings = DayMod.Settings;
            if (!settings.Enabled)
                return;

            if (Find.ScreenshotModeHandler.Active && !settings.ScreenshotMode)
                return;

            Color defaultColor = GUI.color;

            Vector2 textSize = new(m_CachedCustomSize.x + settings.TextGap + m_CachedDayCounterSize.x, Mathf.Max(m_CachedCustomSize.y, m_CachedDayCounterSize.y));

            Rect overlayRect = new(settings.FinalOffset(textSize.x), textSize);
            if (settings.Highlight)
                Widgets.DrawHighlight(overlayRect);

            GUI.BeginGroup(overlayRect);

            settings.CustomTextStyle.Draw(new Rect(0f, 0f, m_CachedCustomSize.x, textSize.y), settings.CustomText, settings.Scale);

            Rect dayRect = new(m_CachedCustomSize.x + settings.TextGap, 0f, m_CachedDayCounterSize.x, textSize.y);
            GUI.BeginGroup(dayRect);

            if (!settings.Animation || m_AnimationTime >= AnimationDuration)
                settings.DayCounterTextStyle.Draw(new Rect(Vector2.zero, dayRect.size), m_CurrentDayDisplay.ToString(), settings.Scale);
            else
                DrawCounterAnimation(settings, textSize);

            GUI.EndGroup();

            GUI.EndGroup();

            GUI.color = defaultColor;
        }

        private void DrawCounterAnimation(DaySettings settings, Vector2 size)
        {
            float progress = Mathf.SmoothStep(0f, 1f, m_AnimationTime / AnimationDuration);
            float shift = progress * size.y;

            Rect lastDayRect = new(new Vector2(0f, -shift), m_CachedDayCounterSize);
            settings.DayCounterTextStyle.Draw(lastDayRect, m_PreviousDay.ToString(), settings.Scale);

            Rect currentDayRect = new(new Vector2(0f, m_CachedDayCounterSize.y - shift), m_CachedDayCounterSize);
            settings.DayCounterTextStyle.Draw(currentDayRect, m_CurrentDayDisplay.ToString(), settings.Scale);
        }

        private void UpdateCachedSize(DaySettings settings)
        {
            const float cTextPaddingFactor = 1.2f;

            m_CachedCustomSize = settings.CustomTextStyle.TextGUIStyle.CalcSize(new GUIContent(settings.CustomText));
            m_CachedCustomSize *= cTextPaddingFactor;

            m_CachedDayCounterSize = settings.DayCounterTextStyle.TextGUIStyle.CalcSize(new GUIContent(m_CurrentDayDisplay.ToString())) * cTextPaddingFactor;
        }
    }
}
