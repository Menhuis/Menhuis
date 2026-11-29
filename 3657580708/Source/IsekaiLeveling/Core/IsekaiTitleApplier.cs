using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using IsekaiLeveling.Patches;

namespace IsekaiLeveling
{
    /// <summary>
    /// Keeps a pawn's build-title trait in step with the build it describes.
    ///
    /// Build titles are LIVE. Spend into INT and you become a Magician; respec out and you
    /// stop being one. That is the opposite of the <see cref="IsekaiTitleDef"/> achievements
    /// (Newcomer, Hero), which are permanent once earned, and it is why this cannot simply
    /// grant a trait once and forget it.
    ///
    /// The trait is applied the way <c>PawnStatGenerator.AssignRankTrait</c> applies rank
    /// traits: constructed with <c>forced: true</c> so it never counts against the pawn's
    /// random trait budget, and removed before the replacement goes on so a pawn can only
    /// ever carry one. Every generated title def uses commonality 0, so pawn generation
    /// cannot hand one out on its own.
    ///
    /// CHEAP TO CALL. It classifies, compares against what the pawn already has, and returns
    /// without touching the trait list when nothing moved, which is the overwhelmingly
    /// common case. Only an actual change to the build does any work.
    /// </summary>
    public static class IsekaiTitleApplier
    {
        /// <summary>Cached def lookup: archetype id to its TraitDef. Built once, after defs load.</summary>
        private static Dictionary<string, TraitDef> defsById;

        private static void EnsureDefs()
        {
            if (defsById != null) return;
            defsById = new Dictionary<string, TraitDef>(IsekaiBuildTitles.Archetypes.Count);
            foreach (var arc in IsekaiBuildTitles.Archetypes)
            {
                var def = DefDatabase<TraitDef>.GetNamedSilentFail(TraitColorPatch.TitleTraitPrefix + arc.id);
                if (def != null) defsById[arc.id] = def;
            }
        }

        /// <summary>
        /// Recompute the pawn's build title and, if it changed, swap the trait.
        /// Returns the title now in force, or a title with <c>Exists == false</c> for none.
        /// </summary>
        public static IsekaiBuildTitles.BuildTitle Refresh(Pawn pawn, IsekaiComponent comp)
        {
            var none = default(IsekaiBuildTitles.BuildTitle);
            try
            {
                if (pawn?.story?.traits == null || comp?.stats == null) return none;

                var title = IsekaiBuildTitles.Classify(comp.stats);

                // Nothing to do if the pawn already carries exactly this title.
                Trait existing = FindTitleTrait(pawn);
                if (title.Exists)
                {
                    string wantDef = TraitColorPatch.TitleTraitPrefix + title.archetype.id;
                    if (existing != null &&
                        existing.def.defName == wantDef &&
                        existing.Degree == (int)title.tier)
                        return title;
                }
                else if (existing == null)
                {
                    return none;
                }

                // A change (not a first grant) marks the moment the pawn's standing moved;
                // the duel narrative uses recency to call a title newly won.
                if (existing != null)
                {
                    pawn.story.traits.RemoveTrait(existing);
                    comp.titleTierChangedTick = Find.TickManager.TicksGame;
                }
                if (!title.Exists) return none;

                EnsureDefs();
                if (!defsById.TryGetValue(title.archetype.id, out TraitDef def) || def == null)
                    return none;

                pawn.story.traits.GainTrait(new Trait(def, (int)title.tier, forced: true));
                return title;
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Build title refresh failed for {pawn?.LabelShortCap}: {ex.Message}");
                return none;
            }
        }

        /// <summary>
        /// Give every pawn already in the save its build title, once, on load.
        ///
        /// The rare tick would get there on its own, but only for pawns that actually tick:
        /// a colonist away in a caravan, a world pawn, or anyone on an unloaded map does not,
        /// so without this pass a save could sit with half its pawns untitled indefinitely.
        /// It also means the titles appear the moment a save with this update opens, rather
        /// than trickling in over the next few seconds.
        ///
        /// Called from Game.FinalizeInit alongside the other on-load passes.
        /// </summary>
        public static void RunOnGameLoad()
        {
            int titled = 0, untitled = 0;
            string sample = null;

            try
            {
                foreach (Pawn pawn in AllRelevantPawns())
                {
                    var comp = pawn.GetComp<IsekaiComponent>();
                    if (comp?.stats == null) continue;

                    var title = Refresh(pawn, comp);
                    if (title.Exists)
                    {
                        titled++;
                        if (sample == null)
                            sample = $"{pawn.LabelShortCap} = {IsekaiBuildTitles.NameFor(title)}";
                    }
                    else untitled++;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Build title load pass failed: {ex.Message}");
            }

            // Dev-only, because "why does nobody have a title" is otherwise invisible: a pawn
            // with no title is indistinguishable from a system that never ran.
            if (Prefs.DevMode)
            {
                Log.Message($"[Isekai Leveling] Build titles on load: {titled} titled, " +
                            $"{untitled} below the {IsekaiBuildTitles.ThresholdFor(IsekaiBuildTitles.LowestTier)} " +
                            $"allocated-point entry threshold." +
                            (sample != null ? $" e.g. {sample}" : ""));
            }
        }

        /// <summary>
        /// Every humanlike the save actually holds: map pawns, plus world pawns, which covers
        /// caravans, quest lodgers and anyone on an unloaded map.
        /// </summary>
        private static IEnumerable<Pawn> AllRelevantPawns()
        {
            var seen = new HashSet<int>();

            if (Find.Maps != null)
            {
                foreach (Map map in Find.Maps)
                {
                    // AllPawns, not AllPawnsSpawned: the unspawned half covers anyone in a
                    // cryptosleep casket or other container. Those pawns do not tick, so a
                    // spawned-only sweep would leave a frozen colonist carrying a retired
                    // title until the day someone thawed them.
                    var list = map?.mapPawns?.AllPawns;
                    if (list == null) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        Pawn p = list[i];
                        if (p != null && !p.Dead && p.RaceProps != null && p.RaceProps.Humanlike
                            && seen.Add(p.thingIDNumber)) yield return p;
                    }
                }
            }

            var world = Find.WorldPawns?.AllPawnsAlive;
            if (world != null)
            {
                foreach (Pawn p in world)
                {
                    if (p != null && !p.Dead && p.RaceProps != null && p.RaceProps.Humanlike
                        && seen.Add(p.thingIDNumber)) yield return p;
                }
            }
        }

        /// <summary>The pawn's current build title without touching anything. Null when none.</summary>
        public static Trait FindTitleTrait(Pawn pawn)
        {
            var all = pawn?.story?.traits?.allTraits;
            if (all == null) return null;
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i];
                if (t?.def != null && t.def.defName.StartsWith(TraitColorPatch.TitleTraitPrefix))
                    return t;
            }
            return null;
        }

        /// <summary>
        /// Display name for the pawn's current build, computed rather than read off the
        /// trait, so callers that only want to draw it do not depend on the trait existing.
        /// Null when the pawn has not committed to anything yet.
        /// </summary>
        public static string CurrentTitleName(IsekaiComponent comp)
        {
            if (comp?.stats == null) return null;
            return IsekaiBuildTitles.NameFor(IsekaiBuildTitles.Classify(comp.stats));
        }
    }
}
