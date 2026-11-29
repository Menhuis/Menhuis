using System.Reflection;
using UnityEngine;
using RimWorld;
using Verse;
using Verse.Sound;

namespace GrazeUp
{
    public class GrazeUpSettings : ModSettings
    {
        public bool grazeInSnow = true;
        public float grazeMinimum = 0.40f;
        public float grazeRemainder = 0.08f;
        public float lifespanScalar = 1f;
        public float lifespanFloor = 0f;
        public float nutritionScalar = 1f;
        public float nutritionRegrowBonus = 2.5f;
        public float nutritionDestroyBonus = 0.5f;
        public List<string> destructiveGrazers = new List<string>();

        private Vector2 scrollPosition;
        private readonly Dictionary<string, string> raceOptions = new Dictionary<string, string>();

        internal void Reset()
        {
            GrazeUpSettings fresh = new GrazeUpSettings();
            foreach (FieldInfo field in GetType().GetFields())
            {
                field.SetValue(this, field.GetValue(fresh));
            }
        }

        override public void ExposeData()
        {
            Scribe_Values.Look(ref grazeInSnow, "grazeInSnow", grazeInSnow, true);
            Scribe_Values.Look(ref grazeMinimum, "grazeMinimum", grazeMinimum, true);
            Scribe_Values.Look(ref grazeRemainder, "grazeRemainder", grazeRemainder, true);
            Scribe_Values.Look(ref lifespanScalar, "lifespanScalar", lifespanScalar, true);
            Scribe_Values.Look(ref lifespanFloor, "lifespanFloor", lifespanFloor, true);
            Scribe_Values.Look(ref nutritionScalar, "nutritionScalar", nutritionScalar, true);
            Scribe_Values.Look(ref nutritionRegrowBonus, "nutritionRegrowBonus", nutritionRegrowBonus, true);
            Scribe_Values.Look(ref nutritionDestroyBonus, "nutritionDestroyBonus", nutritionDestroyBonus, true);

            Scribe_Collections.Look(ref destructiveGrazers, "destructiveGrazers", LookMode.Value);
            if (null == destructiveGrazers) {
                destructiveGrazers = new List<string>();
            }
        }

        public void DoSettingsWindowContents(
            Rect window
        ) {
            Listing_Standard listing = new Listing_Standard();

            if (raceOptions.Count == 0) {
                var edibles = DefDatabase<ThingDef>.AllDefs.Where(x => x.IsCorpse == false && x.race != null && x.race.Eats(FoodTypeFlags.Plant | FoodTypeFlags.Tree));
                foreach (ThingDef t in edibles)
                {
                    raceOptions.Add(t.defName, t.label);
                }
            }

            Rect view = new Rect(0f, 0f, window.width - 16f, 270f + raceOptions.Count * (Text.LineHeight + listing.verticalSpacing) / 3);
            Widgets.BeginScrollView(window, ref scrollPosition, view, true);
            listing.Begin(view);

            listing.CheckboxLabeled("GU_GrazeInSnowName".Translate(), ref grazeInSnow, "GU_GrazeInSnowDesc".Translate());
            listing.SliderLabeled("GU_GrazeMinimumName", ref grazeMinimum, "GU_GrazeMinimumDesc", 0.05f, 0.95f, grazeMinimum.ToStringPercent());
            listing.SliderLabeled("GU_GrazeRemainderName", ref grazeRemainder, "GU_GrazeRemainderDesc", 0.01f, grazeMinimum, grazeRemainder.ToStringPercent());
            listing.SliderLabeled("GU_LifespanName", ref lifespanScalar, "GU_LifespanDesc", 0.1f, 10f, lifespanScalar.ToStringPercent());
            listing.SliderLabeled("GU_LifespanFloorName", ref lifespanFloor, "GU_LifespanFloorDesc", 0f, 60f, lifespanFloor.ToString("F0") + " days");
            listing.SliderLabeled("GU_NutritionName", ref nutritionScalar, "GU_NutritionDesc", 0.1f, 10f, nutritionScalar.ToStringPercent());
            listing.SliderLabeled("GU_NutritionRegrowName", ref nutritionRegrowBonus, "GU_NutritionRegrowDesc", 1f, 10f, nutritionRegrowBonus.ToStringPercent());
            listing.SliderLabeled("GU_NutritionDestroyName", ref nutritionDestroyBonus, "GU_NutritionDestroyDesc", 0f, 10f, nutritionDestroyBonus.ToStringPercent());
            listing.CheckboxList("GU_DestructiveGrazersName", ref destructiveGrazers, "GU_DestructiveGrazersDesc", raceOptions);

            listing.End();
            Widgets.EndScrollView();

            if (grazeRemainder > grazeMinimum) {
                grazeRemainder = grazeMinimum;
            }

            Rect buttonRect = new Rect(
                window.width - 150f,
                window.height + 40f,
                150f,
                40f
            );

            if (Widgets.ButtonText(buttonRect, "GU_ResetToDefault".Translate(), true, false, true)) {
                SoundDefOf.Click.PlayOneShotOnCamera();
                Reset();
            }
        }
    }
}
