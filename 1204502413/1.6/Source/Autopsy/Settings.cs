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
        public static float BasicAutopsyOrganMaxChance = 0.4f;
        public static int BasicAutopsyCorpseAge = 3;
        public static float BasicAutopsyBionicMaxChance = 0f;
        public static float BasicAutopsyMedicalSkillScaling = 1f;
        public static float BasicAutopsyFrozenDecay = 0f;

        public static int AdvancedAutopsyMaxNumberOfOrgans = 99;
        public static float AdvancedAutopsyOrganMaxChance = 0.8f;
        public static int AdvancedAutopsyCorpseAge = 6;
        public static float AdvancedAutopsyBionicMaxChance = 0.4f;
        public static float AdvancedAutopsyMedicalSkillScaling = 1f;
        public static float AdvancedAutopsyFrozenDecay = 0f;

        public static int GlitterAutopsyMaxNumberOfOrgans = 99;
        public static float GlitterAutopsyOrganMaxChance = 0.95f;
        public static int GlitterAutopsyCorpseAge = 12;
        public static float GlitterAutopsyBionicMaxChance = 0.8f;
        public static float GlitterAutopsyMedicalSkillScaling = 1f;
        public static float GlitterAutopsyFrozenDecay = 0f;

        public static int AnimalAutopsyMaxNumberOfOrgans = 99;
        public static float AnimalAutopsyBionicMaxChance = 0.6f;
        public static float AnimalAutopsyMedicalSkillScaling = 0.8f;


        public override void ExposeData()
        {
            Scribe_Values.Look(ref BasicAutopsyMaxNumberOfOrgans, "BasicAutopsyMaxNumberOfOrgans", 99);
            Scribe_Values.Look(ref BasicAutopsyOrganMaxChance, "BasicAutopsyOrganMaxChance", 0.4f);
            Scribe_Values.Look(ref BasicAutopsyCorpseAge, "BasicAutopsyCorpseAge", 3);
            Scribe_Values.Look(ref BasicAutopsyBionicMaxChance, "BasicAutopsyBionicMaxChance", 0f);
            Scribe_Values.Look(ref BasicAutopsyMedicalSkillScaling, "BasicAutopsyMedicalSkillScaling", 1f);
            Scribe_Values.Look(ref BasicAutopsyFrozenDecay, "BasicAutopsyFrozenDecay", 0f);

            Scribe_Values.Look(ref AdvancedAutopsyMaxNumberOfOrgans, "AdvancedAutopsyMaxNumberOfOrgans", 99);
            Scribe_Values.Look(ref AdvancedAutopsyOrganMaxChance, "AdvancedAutopsyOrganMaxChance", 0.8f);
            Scribe_Values.Look(ref AdvancedAutopsyCorpseAge, "AdvancedAutopsyCorpseAge", 6);
            Scribe_Values.Look(ref AdvancedAutopsyBionicMaxChance, "AdvancedAutopsyBionicMaxChance", 0.4f);
            Scribe_Values.Look(ref AdvancedAutopsyMedicalSkillScaling, "AdvancedAutopsyMedicalSkillScaling", 1f);
            Scribe_Values.Look(ref AdvancedAutopsyFrozenDecay, "AdvancedAutopsyFrozenDecay", 0f);

            Scribe_Values.Look(ref GlitterAutopsyMaxNumberOfOrgans, "GlitterAutopsyMaxNumberOfOrgans", 99);
            Scribe_Values.Look(ref GlitterAutopsyOrganMaxChance, "GlitterAutopsyOrganMaxChance", 0.95f);
            Scribe_Values.Look(ref GlitterAutopsyCorpseAge, "GlitterAutopsyCorpseAge", 12);
            Scribe_Values.Look(ref GlitterAutopsyBionicMaxChance, "GlitterAutopsyBionicMaxChance", 0.8f);
            Scribe_Values.Look(ref GlitterAutopsyMedicalSkillScaling, "GlitterAutopsyMedicalSkillScaling", 1f);
            Scribe_Values.Look(ref GlitterAutopsyFrozenDecay, "GlitterAutopsyFrozenDecay", 0f);

            Scribe_Values.Look(ref AnimalAutopsyMaxNumberOfOrgans, "AnimalAutopsyMaxNumberOfOrgans", 99);
            Scribe_Values.Look(ref AnimalAutopsyBionicMaxChance, "AnimalAutopsyBionicMaxChance", 0.6f);
            Scribe_Values.Look(ref AnimalAutopsyMedicalSkillScaling, "AnimalAutopsyMedicalSkillScaling", 0.8f);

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
            listingStandard.TextFieldNumericLabeled("organChanceTitle".Translate(), ref AutopsySettings.BasicAutopsyOrganMaxChance, ref BasicAutopsyOrganMaxChanceString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("corpseAgeTitle".Translate(), ref AutopsySettings.BasicAutopsyCorpseAge, ref BasicAutopsyCorpseAgeString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("bionicChanceTitle".Translate(), ref AutopsySettings.BasicAutopsyBionicMaxChance, ref BasicAutopsyBionicMaxChanceString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("skillScalingTitle".Translate(), ref AutopsySettings.BasicAutopsyMedicalSkillScaling, ref BasicAutopsyMedicalSkillScalingString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("frozenDecayTitle".Translate(), ref AutopsySettings.BasicAutopsyFrozenDecay, ref BasicAutopsyFrozenDecayString, 0f, 1f);
            listingStandard.Gap(12);
            listingStandard.Label("autopsyAdvancedTab".Translate());
            listingStandard.TextFieldNumericLabeled("numberPartsTitle".Translate(), ref AutopsySettings.AdvancedAutopsyMaxNumberOfOrgans, ref AdvancedAutopsyMaxNumberOfOrgansString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("organChanceTitle".Translate(), ref AutopsySettings.AdvancedAutopsyOrganMaxChance, ref AdvancedAutopsyOrganMaxChanceString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("corpseAgeTitle".Translate(), ref AutopsySettings.AdvancedAutopsyCorpseAge, ref AdvancedAutopsyCorpseAgeString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("bionicChanceTitle".Translate(), ref AutopsySettings.AdvancedAutopsyBionicMaxChance, ref AdvancedAutopsyBionicMaxChanceString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("skillScalingTitle".Translate(), ref AutopsySettings.AdvancedAutopsyMedicalSkillScaling, ref AdvancedAutopsyMedicalSkillScalingString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("frozenDecayTitle".Translate(), ref AutopsySettings.AdvancedAutopsyFrozenDecay, ref AdvancedAutopsyFrozenDecayString, 0f, 1f);
            listingStandard.Gap(12);
            listingStandard.Label("autopsyGlitterTab".Translate());
            listingStandard.TextFieldNumericLabeled("numberPartsTitle".Translate(), ref AutopsySettings.GlitterAutopsyMaxNumberOfOrgans, ref GlitterAutopsyMaxNumberOfOrgansString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("organChanceTitle".Translate(), ref AutopsySettings.GlitterAutopsyOrganMaxChance, ref GlitterAutopsyOrganMaxChanceString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("corpseAgeTitle".Translate(), ref AutopsySettings.GlitterAutopsyCorpseAge, ref GlitterAutopsyCorpseAgeString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("bionicChanceTitle".Translate(), ref AutopsySettings.GlitterAutopsyBionicMaxChance, ref GlitterAutopsyBionicMaxChanceString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("skillScalingTitle".Translate(), ref AutopsySettings.GlitterAutopsyMedicalSkillScaling, ref GlitterAutopsyMedicalSkillScalingString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("frozenDecayTitle".Translate(), ref AutopsySettings.GlitterAutopsyFrozenDecay, ref GlitterAutopsyFrozenDecayString, 0f, 1f);
            listingStandard.Gap(12);
            listingStandard.Label("autopsyAnimalTab".Translate());
            listingStandard.TextFieldNumericLabeled("numberPartsTitle".Translate(), ref AutopsySettings.AnimalAutopsyMaxNumberOfOrgans, ref AnimalAutopsyMaxNumberOfOrgansString, 1, 9999);
            listingStandard.TextFieldNumericLabeled("bionicChanceTitle".Translate(), ref AutopsySettings.AnimalAutopsyBionicMaxChance, ref AnimalAutopsyBionicMaxChanceString, 0f, 1f);
            listingStandard.TextFieldNumericLabeled("skillScalingTitle".Translate(), ref AutopsySettings.AnimalAutopsyMedicalSkillScaling, ref AnimalAutopsyMedicalSkillScalingString, 0f, 1f);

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