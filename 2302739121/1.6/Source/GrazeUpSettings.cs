using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using UnityEngine;
using RimWorld;
using Verse;
using Verse.Sound;

namespace GrazeUp
{
    public class GrazeUpSettings : ModSettings
    {
        public bool grazeInSnow = true;
        public float lifespanScalar = 1f;
        public float lifespanFloor = 0f;
        public float nutritionScalar = 1f;
        public float nutritionRegrowBonus = 2.5f;
        public float nutritionDestroyBonus = 0.5f;
        public List<string> destructiveGrazers = new List<string>();

        private Vector2 scrollPosition;
        private Dictionary<string, string> raceOptions = new Dictionary<string, string>();

        internal void Reset()
        {
            GrazeUpSettings fresh = new GrazeUpSettings();
            foreach (FieldInfo field in GetType().GetFields()) {
                field.SetValue(this, field.GetValue(fresh));
            }
        }

        override public void ExposeData()
        {
            Scribe_Values.Look(ref grazeInSnow, "grazeInSnow", grazeInSnow, true);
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
                foreach (ThingDef t in DefDatabase<ThingDef>.AllDefs.Where(x => x.IsCorpse == false && x.race != null && x.race.Eats(FoodTypeFlags.Plant|FoodTypeFlags.Tree))) {
                    raceOptions.Add(t.defName, t.label);
                }
            }

            Rect view = new Rect(0f, 0f, window.width - 16f, 250f + raceOptions.Count * (Text.LineHeight + listing.verticalSpacing) / 3);
            Widgets.BeginScrollView(window, ref scrollPosition, view, true);
            listing.Begin(view);

            listing.CheckboxLabeled("GU_GrazeInSnowName".Translate(), ref grazeInSnow, "GU_GrazeInSnowDesc".Translate());
            listing.SliderLabeled("GU_LifespanName", ref lifespanScalar, "GU_LifespanDesc", 1f, 10f, lifespanScalar.ToStringPercent());
            listing.SliderLabeled("GU_LifespanFloorName", ref lifespanFloor, "GU_LifespanFloorDesc", 0f, 60f, lifespanFloor.ToString("F0") + " days");
            listing.SliderLabeled("GU_NutritionName", ref nutritionScalar, "GU_NutritionDesc", 0.25f, 5f, nutritionScalar.ToStringPercent());
            listing.SliderLabeled("GU_NutritionRegrowName", ref nutritionRegrowBonus, "GU_NutritionRegrowDesc", 1f, 5f, nutritionRegrowBonus.ToStringPercent());
            listing.SliderLabeled("GU_NutritionDestroyName", ref nutritionDestroyBonus, "GU_NutritionDestroyDesc", 0f, 5f, nutritionDestroyBonus.ToStringPercent());
            listing.CheckboxList("GU_DestructiveGrazersName", ref destructiveGrazers, "GU_DestructiveGrazersDesc", raceOptions);

            listing.End();
            Widgets.EndScrollView();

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
