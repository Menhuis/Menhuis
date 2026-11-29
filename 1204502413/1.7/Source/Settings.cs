using HarmonyLib;
using RimWorld;
using System;
using System.Reflection;
using System.Runtime;
using UnityEngine;
using Verse;

namespace Autopsy
{
    public class AutopsySettings : ModSettings
    {
        public static int BasicAutopsyMaxNumberOfOrgans = 99;
        public static int BasicAutopsyOrganMaxChance = 40;
        public static int BasicAutopsyCorpseAge = 3;
        public static int BasicAutopsyBionicMaxChance = 0;
        public static int BasicAutopsyMedicalSkillScaling = 100;
        public static int BasicAutopsyFrozenDecay = 0;

        public static int AdvancedAutopsyMaxNumberOfOrgans = 99;
        public static int AdvancedAutopsyOrganMaxChance = 80;
        public static int AdvancedAutopsyCorpseAge = 6;
        public static int AdvancedAutopsyBionicMaxChance = 40;
        public static int AdvancedAutopsyMedicalSkillScaling = 100;
        public static int AdvancedAutopsyFrozenDecay = 0;

        public static int GlitterAutopsyMaxNumberOfOrgans = 99;
        public static int GlitterAutopsyOrganMaxChance = 95;
        public static int GlitterAutopsyCorpseAge = 12;
        public static int GlitterAutopsyBionicMaxChance = 80;
        public static int GlitterAutopsyMedicalSkillScaling = 100;
        public static int GlitterAutopsyFrozenDecay = 0;

        public static int AnimalAutopsyMaxNumberOfOrgans = 99;
        public static int AnimalAutopsyBionicMaxChance = 60;
        public static int AnimalAutopsyMedicalSkillScaling = 100;


        public override void ExposeData()
        {
            Scribe_Values.Look(ref BasicAutopsyMaxNumberOfOrgans, "BasicAutopsyMaxNumberOfOrgans", 99);
            Scribe_Values.Look(ref BasicAutopsyOrganMaxChance, "BasicAutopsyOrganMaxChance", 40);
            Scribe_Values.Look(ref BasicAutopsyCorpseAge, "BasicAutopsyCorpseAge", 3);
            Scribe_Values.Look(ref BasicAutopsyBionicMaxChance, "BasicAutopsyBionicMaxChance", 0);
            Scribe_Values.Look(ref BasicAutopsyMedicalSkillScaling, "BasicAutopsyMedicalSkillScaling", 100);
            Scribe_Values.Look(ref BasicAutopsyFrozenDecay, "BasicAutopsyFrozenDecay", 0);

            Scribe_Values.Look(ref AdvancedAutopsyMaxNumberOfOrgans, "AdvancedAutopsyMaxNumberOfOrgans", 99);
            Scribe_Values.Look(ref AdvancedAutopsyOrganMaxChance, "AdvancedAutopsyOrganMaxChance", 80);
            Scribe_Values.Look(ref AdvancedAutopsyCorpseAge, "AdvancedAutopsyCorpseAge", 6);
            Scribe_Values.Look(ref AdvancedAutopsyBionicMaxChance, "AdvancedAutopsyBionicMaxChance", 40);
            Scribe_Values.Look(ref AdvancedAutopsyMedicalSkillScaling, "AdvancedAutopsyMedicalSkillScaling", 100);
            Scribe_Values.Look(ref AdvancedAutopsyFrozenDecay, "AdvancedAutopsyFrozenDecay", 0);

            Scribe_Values.Look(ref GlitterAutopsyMaxNumberOfOrgans, "GlitterAutopsyMaxNumberOfOrgans", 99);
            Scribe_Values.Look(ref GlitterAutopsyOrganMaxChance, "GlitterAutopsyOrganMaxChance", 95);
            Scribe_Values.Look(ref GlitterAutopsyCorpseAge, "GlitterAutopsyCorpseAge", 12);
            Scribe_Values.Look(ref GlitterAutopsyBionicMaxChance, "GlitterAutopsyBionicMaxChance", 80);
            Scribe_Values.Look(ref GlitterAutopsyMedicalSkillScaling, "GlitterAutopsyMedicalSkillScaling", 100);
            Scribe_Values.Look(ref GlitterAutopsyFrozenDecay, "GlitterAutopsyFrozenDecay", 0);

            Scribe_Values.Look(ref AnimalAutopsyMaxNumberOfOrgans, "AnimalAutopsyMaxNumberOfOrgans", 99);
            Scribe_Values.Look(ref AnimalAutopsyBionicMaxChance, "AnimalAutopsyBionicMaxChance", 60);
            Scribe_Values.Look(ref AnimalAutopsyMedicalSkillScaling, "AnimalAutopsyMedicalSkillScaling", 80);

            base.ExposeData();

        }


    }
    public class AutopsyOptions : Mod
    {
        AutopsySettings settings;
        public AutopsyOptions(ModContentPack content) : base(content)
        {
            this.settings = GetSettings<AutopsySettings>();
        }

        private static Vector2 scrollPosition;
        private static float height_modifier = 0f;

        public override void DoSettingsWindowContents(Rect inRect)
        {

            Rect outRect = new Rect(0f, 30f, inRect.width, inRect.height - 30f);
            Rect viewRect = new Rect(0f, 0f, inRect.width - 16f, 30f + height_modifier);

            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect); // scroll

            Listing_Standard listingStandard = new Listing_Standard();
            listingStandard.maxOneColumn = true;
            listingStandard.ColumnWidth = viewRect.width * 0.95f;
            listingStandard.Begin(viewRect);

            string BasicAutopsyMaxNumberOfOrgansString = AutopsySettings.BasicAutopsyMaxNumberOfOrgans.ToString();
            string BasicAutopsyOrganMaxChanceString = AutopsySettings.BasicAutopsyOrganMaxChance.ToString();
            string BasicAutopsyCorpseAgeString = AutopsySettings.BasicAutopsyCorpseAge.ToString();
            string BasicAutopsyBionicMaxChanceString = AutopsySettings.BasicAutopsyBionicMaxChance.ToString();
            string BasicAutopsyMedicalSkillScalingString = AutopsySettings.BasicAutopsyMedicalSkillScaling.ToString();
            string BasicAutopsyFrozenDecayString = AutopsySettings.BasicAutopsyFrozenDecay.ToString();

            string AdvancedAutopsyMaxNumberOfOrgansString = AutopsySettings.AdvancedAutopsyMaxNumberOfOrgans.ToString();
            string AdvancedAutopsyOrganMaxChanceString = AutopsySettings.AdvancedAutopsyOrganMaxChance.ToString();
            string AdvancedAutopsyCorpseAgeString = AutopsySettings.AdvancedAutopsyCorpseAge.ToString();
            string AdvancedAutopsyBionicMaxChanceString = AutopsySettings.AdvancedAutopsyBionicMaxChance.ToString();
            string AdvancedAutopsyMedicalSkillScalingString = AutopsySettings.AdvancedAutopsyMedicalSkillScaling.ToString();
            string AdvancedAutopsyFrozenDecayString = AutopsySettings.AdvancedAutopsyFrozenDecay.ToString();

            string GlitterAutopsyMaxNumberOfOrgansString = AutopsySettings.GlitterAutopsyMaxNumberOfOrgans.ToString();
            string GlitterAutopsyOrganMaxChanceString = AutopsySettings.GlitterAutopsyOrganMaxChance.ToString();
            string GlitterAutopsyCorpseAgeString = AutopsySettings.GlitterAutopsyCorpseAge.ToString();
            string GlitterAutopsyBionicMaxChanceString = AutopsySettings.GlitterAutopsyBionicMaxChance.ToString();
            string GlitterAutopsyMedicalSkillScalingString = AutopsySettings.GlitterAutopsyMedicalSkillScaling.ToString();
            string GlitterAutopsyFrozenDecayString = AutopsySettings.GlitterAutopsyFrozenDecay.ToString();

            string AnimalAutopsyMaxNumberOfOrgansString = AutopsySettings.AnimalAutopsyMaxNumberOfOrgans.ToString();
            string AnimalAutopsyBionicMaxChanceString = AutopsySettings.AnimalAutopsyBionicMaxChance.ToString();
            string AnimalAutopsyMedicalSkillScalingString = AutopsySettings.AnimalAutopsyMedicalSkillScaling.ToString();

            listingStandard.Label("autopsyBasicTab".Translate());
            listingStandard.TextFieldNumericLabeled("numberPartsTitle".Translate(), ref AutopsySettings.BasicAutopsyMaxNumberOfOrgans, ref BasicAutopsyMaxNumberOfOrgansString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("organChanceTitle".Translate(), ref AutopsySettings.BasicAutopsyOrganMaxChance, ref BasicAutopsyOrganMaxChanceString, 0, 100);
            listingStandard.TextFieldNumericLabeled("corpseAgeTitle".Translate(), ref AutopsySettings.BasicAutopsyCorpseAge, ref BasicAutopsyCorpseAgeString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("bionicChanceTitle".Translate(), ref AutopsySettings.BasicAutopsyBionicMaxChance, ref BasicAutopsyBionicMaxChanceString, 0, 100);
            listingStandard.TextFieldNumericLabeled("skillScalingTitle".Translate(), ref AutopsySettings.BasicAutopsyMedicalSkillScaling, ref BasicAutopsyMedicalSkillScalingString, 0, 100);
            listingStandard.TextFieldNumericLabeled("frozenDecayTitle".Translate(), ref AutopsySettings.BasicAutopsyFrozenDecay, ref BasicAutopsyFrozenDecayString, 0, 100);
            listingStandard.Gap(12);
            listingStandard.Label("autopsyAdvancedTab".Translate());
            listingStandard.TextFieldNumericLabeled("numberPartsTitle".Translate(), ref AutopsySettings.AdvancedAutopsyMaxNumberOfOrgans, ref AdvancedAutopsyMaxNumberOfOrgansString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("organChanceTitle".Translate(), ref AutopsySettings.AdvancedAutopsyOrganMaxChance, ref AdvancedAutopsyOrganMaxChanceString, 0, 100);
            listingStandard.TextFieldNumericLabeled("corpseAgeTitle".Translate(), ref AutopsySettings.AdvancedAutopsyCorpseAge, ref AdvancedAutopsyCorpseAgeString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("bionicChanceTitle".Translate(), ref AutopsySettings.AdvancedAutopsyBionicMaxChance, ref AdvancedAutopsyBionicMaxChanceString, 0, 100);
            listingStandard.TextFieldNumericLabeled("skillScalingTitle".Translate(), ref AutopsySettings.AdvancedAutopsyMedicalSkillScaling, ref AdvancedAutopsyMedicalSkillScalingString, 0, 100);
            listingStandard.TextFieldNumericLabeled("frozenDecayTitle".Translate(), ref AutopsySettings.AdvancedAutopsyFrozenDecay, ref AdvancedAutopsyFrozenDecayString, 0, 100);
            listingStandard.Gap(12);
            listingStandard.Label("autopsyGlitterTab".Translate());
            listingStandard.TextFieldNumericLabeled("numberPartsTitle".Translate(), ref AutopsySettings.GlitterAutopsyMaxNumberOfOrgans, ref GlitterAutopsyMaxNumberOfOrgansString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("organChanceTitle".Translate(), ref AutopsySettings.GlitterAutopsyOrganMaxChance, ref GlitterAutopsyOrganMaxChanceString, 0, 100);
            listingStandard.TextFieldNumericLabeled("corpseAgeTitle".Translate(), ref AutopsySettings.GlitterAutopsyCorpseAge, ref GlitterAutopsyCorpseAgeString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("bionicChanceTitle".Translate(), ref AutopsySettings.GlitterAutopsyBionicMaxChance, ref GlitterAutopsyBionicMaxChanceString, 0, 100);
            listingStandard.TextFieldNumericLabeled("skillScalingTitle".Translate(), ref AutopsySettings.GlitterAutopsyMedicalSkillScaling, ref GlitterAutopsyMedicalSkillScalingString, 0, 100);
            listingStandard.TextFieldNumericLabeled("frozenDecayTitle".Translate(), ref AutopsySettings.GlitterAutopsyFrozenDecay, ref GlitterAutopsyFrozenDecayString, 0, 100);
            listingStandard.Gap(12);
            listingStandard.Label("autopsyAnimalTab".Translate());
            listingStandard.TextFieldNumericLabeled("numberPartsTitle".Translate(), ref AutopsySettings.AnimalAutopsyMaxNumberOfOrgans, ref AnimalAutopsyMaxNumberOfOrgansString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("bionicChanceTitle".Translate(), ref AutopsySettings.AnimalAutopsyBionicMaxChance, ref AnimalAutopsyBionicMaxChanceString, 0, 100);
            listingStandard.TextFieldNumericLabeled("skillScalingTitle".Translate(), ref AutopsySettings.AnimalAutopsyMedicalSkillScaling, ref AnimalAutopsyMedicalSkillScalingString, 0, 100);
            
            listingStandard.End();
            height_modifier = listingStandard.CurHeight;
            Widgets.EndScrollView();
        }
        public override string SettingsCategory()
        {
            return "AutopsyOptions".Translate();
        }

    }


}