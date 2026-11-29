using RimWorld;
using Verse;
using IsekaiLeveling.Patches;

namespace IsekaiLeveling
{
    /// <summary>
    /// Shared reading of a pawn's build title straight off its trait.
    ///
    /// Deliberately NOT re-running <see cref="IsekaiBuildTitles.Classify"/>: these workers are
    /// called on every social tooltip and every situational-thought recache, and Classify
    /// allocates a list each time. The trait already carries both halves of the answer, its
    /// def is the archetype and its degree is the tier, and the applier keeps it in sync, so
    /// reading it is both cheaper and impossible to disagree with what the player sees.
    /// </summary>
    internal static class TitleRead
    {
        public static bool TryGet(Pawn pawn, out string archetypeId, out TitleTier tier)
        {
            archetypeId = null;
            tier = TitleTier.None;
            Trait t = IsekaiTitleApplier.FindTitleTrait(pawn);
            if (t?.def == null) return false;
            archetypeId = t.def.defName.Substring(TraitColorPatch.TitleTraitPrefix.Length);
            tier = (TitleTier)t.Degree;
            return true;
        }
    }

    /// <summary>
    /// Opinion between pawns who carry build titles.
    ///
    /// Two effects, both of which are about STANDING rather than power, which is what keeps
    /// them distinct from the rank social thoughts already in the mod. Rank asks "how strong
    /// are you"; a title asks "what are you, and how far have you taken it".
    ///
    ///   RENOWN   a pawn whose title outranks yours is someone you look up to, scaled by how
    ///            far ahead they are.
    ///   RIVALRY  two pawns of the SAME discipline at a similar level do not get on. Two Sword
    ///            Saints in one colony are competitors, not colleagues, and that friction is
    ///            the whole reason a discipline ladder is interesting.
    /// </summary>
    public class ThoughtWorker_IsekaiTitleSocial : ThoughtWorker
    {
        /// <summary>Tier gaps at which renown steps up. Index = stage.</summary>
        private const int RenownStage1 = 1, RenownStage2 = 3, RenownStage3 = 5;

        /// <summary>Rivalry needs the same discipline and no more than this many tiers apart.</summary>
        private const int RivalryMaxGap = 1;
        /// <summary>Below this tier nobody is famous enough to be a rival worth resenting.
        /// Saint is now the entry rung, so in practice any two titled pawns of the same
        /// discipline qualify — which is the intent, since a title is rare again.</summary>
        private const TitleTier RivalryMinTier = TitleTier.Saint;

        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (p == null || other == null || p == other) return ThoughtState.Inactive;
            if (!IsekaiLevelingSettings.enableIsekaiMoodThoughts) return ThoughtState.Inactive;
            if (p.RaceProps == null || !p.RaceProps.Humanlike) return ThoughtState.Inactive;
            if (other.RaceProps == null || !other.RaceProps.Humanlike) return ThoughtState.Inactive;
            if (!RelationsUtility.PawnsKnowEachOther(p, other)) return ThoughtState.Inactive;

            if (!TitleRead.TryGet(other, out string theirArc, out TitleTier theirTier))
                return ThoughtState.Inactive;

            TitleRead.TryGet(p, out string myArc, out TitleTier myTier);

            switch (def.defName)
            {
                case "Isekai_TitleRenown":
                {
                    // An untitled pawn is below every tier, not equal to Beginner.
                    int mine = myTier == TitleTier.None ? -1 : (int)myTier;
                    int gap = (int)theirTier - mine;
                    if (gap >= RenownStage3) return ThoughtState.ActiveAtStage(2);
                    if (gap >= RenownStage2) return ThoughtState.ActiveAtStage(1);
                    if (gap >= RenownStage1) return ThoughtState.ActiveAtStage(0);
                    return ThoughtState.Inactive;
                }

                case "Isekai_TitleRivalry":
                {
                    if (myArc == null || myArc != theirArc) return ThoughtState.Inactive;
                    if (myTier < RivalryMinTier || theirTier < RivalryMinTier) return ThoughtState.Inactive;
                    int gap = (int)theirTier - (int)myTier;
                    if (gap < 0) gap = -gap;
                    return gap <= RivalryMaxGap ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
                }
            }

            return ThoughtState.Inactive;
        }
    }

    /// <summary>
    /// The mood a pawn takes from carrying a title worth carrying.
    ///
    /// Only from Saint upward, because that is where the grammar changes from "an advanced
    /// practitioner" to "a station other people recognise", and being locally competent is not
    /// something a pawn walks around feeling good about. Four stages so the top of the ladder
    /// is felt rather than merely displayed.
    /// </summary>
    public class ThoughtWorker_IsekaiTitleBearing : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p?.RaceProps == null || !p.RaceProps.Humanlike) return ThoughtState.Inactive;
            if (!IsekaiLevelingSettings.enableIsekaiMoodThoughts) return ThoughtState.Inactive;
            if (!TitleRead.TryGet(p, out _, out TitleTier tier)) return ThoughtState.Inactive;
            if (tier < IsekaiBuildTitles.FirstDisciplineTier) return ThoughtState.Inactive;

            // Saint..God maps onto stages 0..3.
            int stage = (int)tier - (int)IsekaiBuildTitles.FirstDisciplineTier;
            return ThoughtState.ActiveAtStage(stage);
        }
    }
}
