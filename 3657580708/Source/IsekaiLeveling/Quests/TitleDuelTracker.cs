using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;
using IsekaiLeveling.MobRanking;
using IsekaiLeveling.Quests;

namespace IsekaiLeveling
{
    /// <summary>
    /// Title duels: once a colonist's build title reaches Saint, rivals start coming for it.
    ///
    /// THE SHAPE OF IT. Roughly once a year per titled pawn, a challenger calls one of your
    /// Saints (or above) out by name. A duelling ground is marked five to ten tiles from the
    /// colony, the challenged pawn travels there ALONE, and the two fight until one of them
    /// can no longer stand. The challenger carries their stake in silver; win, and it is on
    /// the body. This is guild-addon style flow, letters and a world site with an internal
    /// state machine, not a vanilla Quest object.
    ///
    /// THE CHALLENGER IS A MIRROR. They carry the SAME archetype as the champion's title,
    /// built by copying the champion's own stat allocation with tier-flavoured variance and
    /// then clamping the defining stats into the same tier band, so classification is
    /// guaranteed to land on the same title. Level is computed from the resulting points the
    /// same way every pawn's is, the rank trait follows the level, and because the stats are
    /// written before spawn, the title applier hands them the matching title trait on spawn
    /// and the rivalry social thought fires against the champion for free.
    ///
    /// HONOUR RULES, ENFORCED. The challenge is to one name. Arrive with company (colonist
    /// or mech) and the challenger never shows: the duel is void and the stake is withdrawn,
    /// so there is nothing to gank. Send the wrong colonist alone, same. Drop reinforcements
    /// mid-duel and the challenger pockets the stake and walks. The champion being downed is
    /// defeat, not death: the winner staunches the worst of the bleeding and leaves, because
    /// this was a duel and not an execution.
    ///
    /// Site removal follows the hunt quests' HasMap rule: a site is never destroyed while
    /// its map is open, so a caravan standing on it is never orphaned.
    /// </summary>
    public class TitleDuelTracker : GameComponent
    {
        private enum DuelState
        {
            None = 0,
            Pending = 1,     // letter sent, site placed, waiting for arrival
            Fighting = 2,    // champion arrived alone, challenger spawned
            Concluded = 3    // terminal; waiting for the site map to close before cleanup
        }

        // ── Tunables ────────────────────────────────────────────────────────────

        /// <summary>Expected duels per pawn per year: one. RimWorld year = 60 days.</summary>
        private const float DailyChancePerPawn = 1f / 60f;
        /// <summary>Days the challenge stands before the challenger withdraws.</summary>
        private const int ChallengeDays = 15;
        /// <summary>Days a pawn is left alone after any duel of theirs concludes.</summary>
        private const int PerPawnCooldownDays = 30;
        /// <summary>World distance of the duelling ground, in tiles.</summary>
        private const int MinTiles = 5, MaxTiles = 10;
        /// <summary>"The ink on your name is barely dry" window, in ticks (30 days).</summary>
        private const int FreshTitleTicks = 30 * 60000;

        // ── State (scribed) ─────────────────────────────────────────────────────

        private int state;
        private Pawn champion;
        private Pawn challenger;
        private Site site;
        private int deadlineTick;
        private bool challengerSpawned;
        private int silverStake;

        /// <summary>
        /// Everything the stake promised, as made: the silver stacks and each enchanted
        /// piece of the kit. Kept so a void can withdraw it WHEREVER it is by then. A
        /// rival who is down or dead has already dropped inventory and weapons on the
        /// ground, where looking through what he carries finds only his armour.
        /// </summary>
        private List<Thing> stakeThings = new List<Thing>();
        private string archetypeId;
        private int tier;

        private int lastRolledDay = -1;
        private int totalDuels;
        private Dictionary<int, int> duelsPerPawn = new Dictionary<int, int>();
        private Dictionary<int, int> cooldownUntil = new Dictionary<int, int>();

        public TitleDuelTracker(Game game) { }

        /// <summary>The live tracker for the running game, or null outside a game.</summary>
        public static TitleDuelTracker Get() => Verse.Current.Game?.GetComponent<TitleDuelTracker>();

        /// <summary>
        /// True while <paramref name="p"/> is one of the two pawns of a duel being FOUGHT.
        /// The duel-focus guards (TitleDuelFocus.cs) read this before refusing a mental
        /// state, a faction change or a mind wipe. Off while the duel is pending and the
        /// moment it concludes, so the rest of the game is untouched.
        /// </summary>
        public static bool IsFocused(Pawn p)
        {
            if (p == null) return false;
            TitleDuelTracker t = Get();
            return t != null && t.state == (int)DuelState.Fighting
                && (p == t.champion || p == t.challenger);
        }

        // ── Dev API ─────────────────────────────────────────────────────────────
        // Exposed for the debug actions so testing a duel does not mean waiting on a
        // 1-in-60-per-day roll. Everything here goes through the same TryStartDuel the
        // real roll uses, so what gets tested is the real path and not a parallel one.

        /// <summary>
        /// Force a challenge against a specific pawn, ignoring the roll, the cooldown and
        /// the Saint floor. <paramref name="tierOverride"/> lets a tester see any tier's
        /// narrative on a pawn who has not earned it; the challenger is still mirrored from
        /// the pawn's real allocation, so an under-levelled champion gets a fair fight for
        /// their stats rather than a Sword God dropped on a Beginner.
        ///
        /// Returns null on success, or a human-readable reason it could not start.
        /// </summary>
        public string ForceChallenge(Pawn champ, TitleTier? tierOverride = null)
        {
            if (champ == null || champ.Dead) return "No pawn selected, or the pawn is dead.";
            if (champ.Map == null || !champ.Spawned) return "Pawn is not spawned on a map.";
            if (champ.Faction != Faction.OfPlayer) return "Duels are only issued against player colonists.";

            var comp = IsekaiComponent.GetCached(champ);
            if (comp?.stats == null) return $"{champ.LabelShortCap} has no Isekai stats.";

            // Prefer the pawn's real title; fall back to whatever their build classifies as,
            // and finally to the archetype of whichever stat they lead with, so a pawn who
            // has spent too little to hold a title can still be tested by a dev command.
            TitleRead.TryGet(champ, out string arc, out TitleTier realTier);
            if (arc == null)
            {
                var classified = IsekaiBuildTitles.Classify(comp.stats);
                arc = classified.Exists
                    ? classified.archetype.id
                    : (IsekaiBuildTitles.ForStat(
                           IsekaiBuildTitles.LeadingStat(comp.stats, out _))?.id ?? "Sword");
            }

            TitleTier useTier = tierOverride
                ?? (realTier >= IsekaiBuildTitles.FirstDisciplineTier
                        ? realTier
                        : IsekaiBuildTitles.FirstDisciplineTier);

            // A duel already running would fight this one for the single state slot.
            if (state != (int)DuelState.None)
            {
                AbortCurrent(silent: true);
                // Abort cannot destroy a site whose map is still loaded, so it parks in
                // Concluded until that map closes. Starting a new duel now would overwrite
                // the site reference and strand the old one on the world map for good.
                if (state != (int)DuelState.None)
                    return "A duel site is still open. Leave or close that map first, then retry.";
            }

            return TryStartDuel(champ, arc, useTier, champ.Map)
                ? null
                : "Could not place a duelling ground within range. Try from a different map or tile.";
        }

        /// <summary>Tear down whatever duel is running: despawn the challenger, drop the site, clear state.</summary>
        public void AbortCurrent(bool silent = false)
        {
            try
            {
                if (state == (int)DuelState.None) return;

                if (challenger != null && challenger.Spawned) challenger.DeSpawn();
                DiscardChallenger(challenger);

                if (site != null && !site.Destroyed && !site.HasMap) site.Destroy();
                else if (site != null && !site.Destroyed)
                {
                    // Map still open: destroying now would orphan anyone standing on it, so
                    // hand it to the Concluded path, which waits for the map to close.
                    state = (int)DuelState.Concluded;
                    challenger = null;
                    if (!silent) Messages.Message("Duel aborted; site clears when its map closes.", MessageTypeDefOf.TaskCompletion);
                    return;
                }

                Cleanup();
                if (!silent) Messages.Message("Title duel aborted.", MessageTypeDefOf.TaskCompletion);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Duel abort failed: {ex.Message}");
                Cleanup();
            }
        }

        /// <summary>Multi-line summary of duel state, for the debug log.</summary>
        public string DescribeState()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("[Isekai] Title duel state");
            sb.AppendLine($"  enabled       : {IsekaiLevelingSettings.EnableTitleDuels}");
            sb.AppendLine($"  state         : {(DuelState)state}");
            sb.AppendLine($"  champion      : {champion?.LabelShortCap ?? "none"}");
            sb.AppendLine($"  challenger    : {challenger?.LabelShortCap ?? "none"}"
                          + (challenger != null ? $" (spawned: {challengerSpawned})" : ""));
            sb.AppendLine($"  contested     : {(archetypeId != null ? IsekaiBuildTitles.NameFor(IsekaiBuildTitles.ById(archetypeId), (TitleTier)tier) : "none")}");
            sb.AppendLine($"  stake         : {silverStake} silver");
            sb.AppendLine($"  site          : {(site == null ? "none" : site.HasMap ? "placed, map OPEN" : "placed, no map")}");
            if (state == (int)DuelState.Pending)
                sb.AppendLine($"  days left     : {Mathf.Max(0, (deadlineTick - Find.TickManager.TicksGame)) / 60000f:0.0}");
            sb.AppendLine($"  duels so far  : {totalDuels}");

            int now = Find.TickManager.TicksGame;
            var eligible = new List<string>();
            foreach (Map map in Find.Maps)
            {
                if (map == null || !map.IsPlayerHome) continue;
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    if (!TitleRead.TryGet(p, out string a, out TitleTier t)) continue;
                    if (t < IsekaiBuildTitles.FirstDisciplineTier) continue;
                    bool cd = cooldownUntil.TryGetValue(p.thingIDNumber, out int until) && now < until;
                    eligible.Add($"    {p.LabelShortCap}: {IsekaiBuildTitles.NameFor(IsekaiBuildTitles.ById(a), t)}"
                                 + (cd ? $" (cooldown {(until - now) / 60000f:0.0}d)" : ""));
                }
            }
            sb.AppendLine(eligible.Count > 0
                ? "  eligible now  :\n" + string.Join("\n", eligible)
                : "  eligible now  : none (no colonist holds a Saint or higher title)");
            return sb.ToString();
        }

        /// <summary>Pull the pending challenge's deadline to now, to test the withdrawal path.</summary>
        public bool ExpireNow()
        {
            if (state != (int)DuelState.Pending) return false;
            deadlineTick = Find.TickManager.TicksGame - 1;
            return true;
        }

        /// <summary>Clear the per-pawn cooldowns so a pawn can be duelled again immediately.</summary>
        public void ClearCooldowns() => cooldownUntil.Clear();

        /// <summary>
        /// True while a living champion (downed included) is physically on this site's
        /// map with a duel underway or just concluded. While this holds, the map must not
        /// close and the site must not be destroyed: a defeated champion lying alone on
        /// the field is a pawn waiting for rescue, not an abandoned map.
        /// </summary>
        public bool IsChampionStrandedOn(Site s)
        {
            if (s == null || site != s || state == (int)DuelState.None) return false;
            if (champion == null || champion.Destroyed || !s.HasMap) return false;

            // A slain champion holds the ground too: the death letter promises the body
            // and everything on the field remains, and a corpse does not block vanilla
            // map removal on its own, so without this the field evaporates under the
            // corpse and the gear. Held-chain checks throughout, so a pawn mid-carry or
            // a corpse on a stretcher still counts as present.
            if (champion.Dead)
            {
                var corpse = champion.Corpse;
                return corpse != null && !corpse.Destroyed && corpse.MapHeld == s.Map;
            }
            return champion.MapHeld == s.Map;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref state, "duelState", 0);
            Scribe_References.Look(ref champion, "duelChampion");
            Scribe_References.Look(ref challenger, "duelChallenger");
            Scribe_References.Look(ref site, "duelSite");
            Scribe_Values.Look(ref deadlineTick, "duelDeadline", 0);
            Scribe_Values.Look(ref challengerSpawned, "duelChallengerSpawned", false);
            Scribe_Values.Look(ref silverStake, "duelSilverStake", 0);
            Scribe_Collections.Look(ref stakeThings, "duelStakeThings", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (stakeThings == null) stakeThings = new List<Thing>();
                stakeThings.RemoveAll(th => th == null);
            }
            Scribe_Values.Look(ref archetypeId, "duelArchetype");
            Scribe_Values.Look(ref tier, "duelTier", 0);
            Scribe_Values.Look(ref lastRolledDay, "duelLastRolledDay", -1);
            Scribe_Values.Look(ref totalDuels, "duelTotal", 0);
            Scribe_Collections.Look(ref duelsPerPawn, "duelsPerPawn", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref cooldownUntil, "duelCooldowns", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (duelsPerPawn == null) duelsPerPawn = new Dictionary<int, int>();
                if (cooldownUntil == null) cooldownUntil = new Dictionary<int, int>();
            }
        }

        // ── Tick ────────────────────────────────────────────────────────────────

        public override void GameComponentTick()
        {
            int t = Find.TickManager.TicksGame;
            // The state machine has to notice a downed pawn promptly; the roll is daily.
            if (t % 250 == 137) TickStateMachine(t);
            if (t % 2500 == 1731) TryDailyRoll();
        }

        // ── The yearly roll ─────────────────────────────────────────────────────

        private void TryDailyRoll()
        {
            try
            {
                if (!IsekaiLevelingSettings.EnableTitleDuels) return;
                if (state != (int)DuelState.None) return;   // one challenge at a time

                int day = GenDate.DaysPassed;
                if (day == lastRolledDay) return;
                lastRolledDay = day;

                int now = Find.TickManager.TicksGame;
                foreach (Map map in Find.Maps)
                {
                    if (map == null || !map.IsPlayerHome) continue;
                    var colonists = map.mapPawns.FreeColonistsSpawned;
                    for (int i = 0; i < colonists.Count; i++)
                    {
                        Pawn p = colonists[i];
                        if (p == null || p.Dead || p.Downed) continue;
                        if (cooldownUntil.TryGetValue(p.thingIDNumber, out int until) && now < until) continue;

                        if (!TitleRead.TryGet(p, out string arc, out TitleTier pawnTier)) continue;
                        if (pawnTier < IsekaiBuildTitles.FirstDisciplineTier) continue;

                        if (!Rand.Chance(DailyChancePerPawn)) continue;
                        if (TryStartDuel(p, arc, pawnTier, map)) return;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Title duel roll failed: {ex.Message}");
            }
        }

        // ── Creating the challenge ──────────────────────────────────────────────

        private bool TryStartDuel(Pawn champ, string arc, TitleTier champTier, Map homeMap)
        {
            var archetype = IsekaiBuildTitles.ById(arc);
            var comp = IsekaiComponent.GetCached(champ);
            if (archetype == null || comp?.stats == null) return false;

            if (!TryFindDuelTile(homeMap.Tile, out PlanetTile tile)) return false;

            Pawn rival = GenerateChallenger(champ, comp, archetype, champTier, homeMap);
            if (rival == null) return false;

            SitePartDef partDef = DefDatabase<SitePartDef>.GetNamedSilentFail("Isekai_DuelGrounds")
                               ?? DefDatabase<SitePartDef>.GetNamedSilentFail("Isekai_HuntGrounds")
                               ?? DefDatabase<SitePartDef>.GetNamedSilentFail("ItemStash");
            Site s = partDef != null ? SiteMaker.MakeSite(partDef, tile, faction: null, threatPoints: 0f) : null;
            if (s == null) { DiscardChallenger(rival); return false; }

            s.customLabel = "Isekai_Duel_SiteLabel".Translate(rival.LabelShortCap);
            Find.WorldObjects.Add(s);

            champion = champ;
            challenger = rival;
            site = s;
            archetypeId = arc;
            tier = (int)champTier;
            deadlineTick = Find.TickManager.TicksGame + ChallengeDays * 60000;
            challengerSpawned = false;
            state = (int)DuelState.Pending;

            SendChallengeLetter(champ, rival, archetype, champTier, comp);

            totalDuels++;
            duelsPerPawn[champ.thingIDNumber] = DuelsFor(champ) + 1;
            return true;
        }

        private int DuelsFor(Pawn p) =>
            p != null && duelsPerPawn.TryGetValue(p.thingIDNumber, out int n) ? n : 0;

        /// <summary>Mirrors the hunt worker's tile search, at duel distance.</summary>
        private static bool TryFindDuelTile(PlanetTile root, out PlanetTile tile)
        {
            tile = PlanetTile.Invalid;
            var grid = Find.WorldGrid;
            if (grid == null || !grid.InBounds(root)) return false;

            Predicate<PlanetTile> validator = t =>
                grid.InBounds(t) && !grid[t].WaterCovered && !Find.World.Impassable(t)
                && !Find.WorldObjects.AnyWorldObjectAt(t);

            if (TileFinder.TryFindPassableTileWithTraversalDistance(
                    root, MinTiles, MaxTiles, out PlanetTile found, validator,
                    ignoreFirstTilePassability: false, tileFinderMode: TileFinderMode.Random,
                    canTraverseImpassable: false, exitOnFirstTileFound: false))
            { tile = found; return true; }

            // Same relaxation rule as the hunts: open the inner edge, never the ceiling.
            if (TileFinder.TryFindPassableTileWithTraversalDistance(
                    root, 1, MaxTiles, out found, validator,
                    ignoreFirstTilePassability: false, tileFinderMode: TileFinderMode.Random,
                    canTraverseImpassable: false, exitOnFirstTileFound: false))
            { tile = found; return true; }

            return false;
        }

        // ── The challenger ──────────────────────────────────────────────────────

        /// <summary>Silver the challenger stakes, by the tier being contested.</summary>
        private static int RollStake(TitleTier t)
        {
            switch (t)
            {
                case TitleTier.King:    return Rand.RangeInclusive(2000, 2600);
                case TitleTier.Emperor: return Rand.RangeInclusive(3200, 4200);
                case TitleTier.God:     return Rand.RangeInclusive(5000, 6500);
                default:                return Rand.RangeInclusive(1200, 1700);   // Saint
            }
        }

        /// <summary>
        /// Build the rival. The stats are the important part and are constructed rather than
        /// rolled: copy the champion's allocation with tier-flavoured variance, then clamp the
        /// DEFINING stats into the contested tier's band and squash the rest under the
        /// classification rules, so Classify provably returns the same archetype and tier.
        ///
        /// The variance direction is the narrative: a Saint challenger is hungry but not
        /// necessarily ready (90-105% of the champion), a God challenger genuinely believes
        /// they are the stronger and often is (100-115%).
        /// </summary>
        private Pawn GenerateChallenger(Pawn champ, IsekaiComponent champComp,
                                        IsekaiBuildTitles.Archetype arc, TitleTier t, Map homeMap)
        {
            try
            {
                Faction faction = IncidentWorker_IsekaiHunt.GetHostileFactionForBounty();
                if (faction == null) return null;
                stakeThings.Clear();   // a new rival, a new stake

                PawnKindDef kind = KindFor(arc);
                var req = new PawnGenerationRequest(
                    kind, faction, PawnGenerationContext.NonPlayer, homeMap.Tile,
                    forceGenerateNewPawn: true, allowDowned: false, allowDead: false);
                // Same fix as the bounty pawns: no auto-generated relatives, they are not
                // saved with the duel and turn into null-relation warnings on load.
                req.RelationWithExtraPawnChanceFactor = 0f;
                req.ColonistRelationChanceFactor = 0f;

                Pawn rival = PawnGenerator.GeneratePawn(req);
                if (rival == null) return null;

                IncidentWorker_IsekaiHunt.EnsureCombatCapable(rival);

                // Stats. This runs AFTER GeneratePawn, so the generation postfix (role
                // redistribution, second-chance stat init) has already fired and cannot
                // wipe what is written here.
                var comp = rival.GetComp<IsekaiComponent>();
                if (comp == null) { DiscardChallenger(rival); return null; }
                if (comp.stats == null) comp.stats = new IsekaiStatAllocation();

                BuildMirroredStats(champComp.stats, comp.stats, arc, t);

                // Level DERIVES FROM THE MIRRORED POINTS, deliberately, even when that
                // reads higher than the champion's own displayed level. A player pawn can
                // carry far more points than level x pointsPerLevel (the legacy Protagonist
                // +2 per level, Summoned Hero, Slow Grind, star fragments), which means the
                // pawn FIGHTS above its label. The mirror answers the real power: a SSS-549
                // champion hauling Nation-grade points draws a Nation-labelled rival,
                // because that is what those points actually are. This was reported as a
                // bug once and confirmed as the intended read; do not "fix" it into
                // mirroring the champion's displayed level.
                comp.currentLevel = PawnStatGenerator.CalculateLevelFromStats(comp.stats);
                comp.currentXP = 0;
                comp.statsInitialized = true;
                comp.traitsRolled = true;
                PawnStatGenerator.AssignRankTrait(rival, MobRankUtility.RankStringFromLevel(comp.currentLevel));

                // The title trait itself: granted now so the challenge letter and the world
                // pawn are already wearing it; the spawn refresh will agree with it.
                IsekaiTitleApplier.Refresh(rival, comp);

                // Constellation, chosen rather than left to role detection. Setting it BEFORE
                // spawn is what makes it stick: PostSpawnSetup only auto-assigns when the tree
                // is empty, so a pre-set tree sends it down the AutoSpendAccumulated branch
                // instead, and RetroactiveGrant has already credited level/5 points for it to
                // spend into the tree that was picked here.
                if (comp.passiveTree != null && string.IsNullOrEmpty(comp.passiveTree.assignedTree))
                    comp.passiveTree.assignedTree = ConstellationFor(arc.id);

                OutfitForDuel(rival, arc, t);

                // The stake rides in the inventory. Win the duel and it is on the body,
                // which IS the quest reward; no reward-granting code, nothing to misplace.
                silverStake = RollStake(t);
                int remaining = silverStake;
                while (remaining > 0)
                {
                    Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                    silver.stackCount = Mathf.Min(remaining, silver.def.stackLimit);
                    remaining -= silver.stackCount;
                    if (rival.inventory.innerContainer.TryAdd(silver))
                        stakeThings.Add(silver);
                }

                // THE FIX for the level-7-rank-F rival: lock the authored character so
                // the raid ranker (and every other automatic mutator) stands down, then
                // roll his psycasts explicitly, since the lock suppresses the automatic
                // spawn-time roll along with everything else.
                comp.forgeLocked = true;
                Compatibility.VPEPsycastRankBonus.TryApplyForced(rival, comp);

                if (!rival.IsWorldPawn())
                    Find.WorldPawns.PassToWorld(rival, PawnDiscardDecideMode.KeepForever);
                return rival;
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Challenger generation failed: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Write the challenger's allocation so classification lands exactly on
        /// (archetype, tier). Works in allocated points, mirroring Classify.
        /// </summary>
        private static void BuildMirroredStats(IsekaiStatAllocation champ, IsekaiStatAllocation outStats,
                                               IsekaiBuildTitles.Archetype arc, TitleTier t)
        {
            int baseVal = IsekaiStatAllocation.BASE_STAT_VALUE;
            int lo = IsekaiBuildTitles.ThresholdFor(t);
            // Stay inside the band so the mirrored title reads the SAME tier, not one above.
            int hi = t >= TitleTier.God ? int.MaxValue : IsekaiBuildTitles.ThresholdFor(t + 1) - 1;

            float scale = t >= TitleTier.God ? Rand.Range(1.00f, 1.15f)
                        : t >= TitleTier.King ? Rand.Range(0.95f, 1.10f)
                        : Rand.Range(0.90f, 1.05f);

            int Alloc(int raw) => Mathf.Max(0, raw - baseVal);
            int Jitter(int v) => Mathf.RoundToInt(v * scale * Rand.Range(0.94f, 1.06f));

            var src = new Dictionary<IsekaiStatType, int>
            {
                { IsekaiStatType.Strength,     Alloc(champ.strength) },
                { IsekaiStatType.Vitality,     Alloc(champ.vitality) },
                { IsekaiStatType.Dexterity,    Alloc(champ.dexterity) },
                { IsekaiStatType.Intelligence, Alloc(champ.intelligence) },
                { IsekaiStatType.Wisdom,       Alloc(champ.wisdom) },
                { IsekaiStatType.Charisma,     Alloc(champ.charisma) },
            };
            var dst = new Dictionary<IsekaiStatType, int>();
            foreach (var kv in src) dst[kv.Key] = Jitter(kv.Value);

            {
                // Pure: tier reads from the primary; everything else stays under 0.6 of it.
                int a = Mathf.Clamp(dst[arc.primary], lo, hi == int.MaxValue ? Math.Max(dst[arc.primary], lo) : hi);
                dst[arc.primary] = a;
                int cap = Mathf.FloorToInt(a * 0.55f);
                foreach (var k in dst.Keys.ToList())
                    if (k != arc.primary && dst[k] > cap) dst[k] = cap;
            }

            outStats.strength     = baseVal + dst[IsekaiStatType.Strength];
            outStats.vitality     = baseVal + dst[IsekaiStatType.Vitality];
            outStats.dexterity    = baseVal + dst[IsekaiStatType.Dexterity];
            outStats.intelligence = baseVal + dst[IsekaiStatType.Intelligence];
            outStats.wisdom       = baseVal + dst[IsekaiStatType.Wisdom];
            outStats.charisma     = baseVal + dst[IsekaiStatType.Charisma];
            outStats.availableStatPoints = 0;

            // Belt and braces: if variance still pushed the shape off the archetype, snap to
            // an undisputed copy of the champion's own allocation, which by definition
            // classifies identically.
            var check = IsekaiBuildTitles.Classify(outStats);
            if (!check.Exists || check.archetype.id != arc.id)
            {
                outStats.strength = champ.strength; outStats.vitality = champ.vitality;
                outStats.dexterity = champ.dexterity; outStats.intelligence = champ.intelligence;
                outStats.wisdom = champ.wisdom; outStats.charisma = champ.charisma;
            }
        }

        /// <summary>
        /// The constellation a challenger of each discipline actually trained in.
        ///
        /// Without this the rival falls through to <c>TreeAutoAssigner</c>, which picks from a
        /// pool chosen by ROLE (melee / ranged / scholar / speaker / healer). Five roles cannot
        /// separate twenty-two disciplines, so a Truth rival could roll Beastmaster and a Fist
        /// rival, who carries no weapon by design, gives role detection nothing to read at all.
        /// A duel is the one fight where the rival's build is the entire point, so it is chosen
        /// rather than guessed.
        ///
        /// Mapped against what the trees actually CONTAIN rather than what they are called,
        /// counted out of the tree defs:
        ///   Knight     MeleeDamage 23, MaxHealth 17   the durable bruiser
        ///   Berserker  MeleeDamage 17, MoveSpeed 14   raw offence, no defence
        ///   Duelist    Dodge 30, Damage 30, Hit 28    pure melee skill
        ///   Paladin    MaxHealth 20, Social 11, DR 10 the wall that also leads
        ///   Survivor   Immunity 21, RestRate 15       endurance, zero combat
        ///   Ranger     Accuracy 28, MoveSpeed 23      the ONLY tree with shooting nodes
        ///   Mage       Research 17, Meditation 17     arcane, quietly defensive
        ///   Sage       TendQuality 18, MentalBreak 15 wisdom and composure
        ///   Leader     Social 25, Negotiation 24      presence
        ///
        /// Archer takes Ranger because it is the only tree that improves a gun at all; giving
        /// a marksman anything else would leave them mechanically crippled in the one fight
        /// they exist for. Crafter, Alchemist and Beastmaster appear nowhere on purpose: they
        /// carry no combat nodes, and a challenger who cannot fight is not a challenge.
        ///
        /// Seven entries, one per archetype, since the dual builds were merged away.
        /// </summary>
        private static readonly Dictionary<string, string> ConstellationByArchetype =
            new Dictionary<string, string>
            {
                { "Sword",       "Berserker" },   // everything in the arm, nothing held back
                { "Archer",      "Ranger"    },
                { "Magic",       "Mage"      },
                { "Voice",       "Leader"    },
                { "Warlord",     "Duelist"   },   // speed and force together
                { "Warmage",     "Knight"    },   // the blade half is what wins the duel
                { "Stormcaller", "Ranger"    },   // still the only tree that improves a gun
            };

        private static string ConstellationFor(string archetypeId) =>
            archetypeId != null && ConstellationByArchetype.TryGetValue(archetypeId, out string c)
                ? c : "Knight";

        private static PawnKindDef KindFor(IsekaiBuildTitles.Archetype arc)
        {
            string kindName;
            switch (arc.id)
            {
                case "Sword": case "Warlord": case "Warmage":
                    kindName = "Mercenary_Slasher"; break;
                case "Archer": case "Stormcaller":
                    kindName = "Mercenary_Sniper"; break;
                default:
                    kindName = "Mercenary_Elite"; break;
            }
            return DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName)
                ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Gunner")
                ?? PawnKindDefOf.Pirate;
        }

        /// <summary>
        /// Full battle dress for the rival: signature weapon, a real sidearm, and armour
        /// scaled to the contested tier. Replaces the old weapon-only pass.
        ///
        /// The kind loadout is FACTION gear: a mercenary flak vest and a bag with beer in
        /// it. Beer counts as a melee weapon, so Simple Sidearms would genuinely have a
        /// Saint draw a bottle when the fight closed in, and Origin had no signature
        /// weapon at all, keeping whatever junk the kind rolled. So the bag is swept of
        /// every weapon-shaped thing first, and everything the rival then carries is
        /// chosen: primary by archetype, one themed backup registered with Simple
        /// Sidearms, armour by tier. All of it drops with the body, so the kit is also
        /// the duel loot table.
        /// </summary>
        private static void OutfitForDuel(Pawn rival, IsekaiBuildTitles.Archetype arc, TitleTier t)
        {
            QualityCategory q = t >= TitleTier.God ? QualityCategory.Legendary
                              : t >= TitleTier.Emperor ? QualityCategory.Masterwork
                              : t >= TitleTier.King ? QualityCategory.Masterwork
                              : QualityCategory.Excellent;

            // The bag first: out with the beer, the spare junk pistols and anything else
            // weapon-shaped the kind packed. Silver is staked AFTER this runs, so the
            // sweep can never touch it.
            Compatibility.SimpleSidearmsCompatibility.StripInventoryWeapons(rival);

            try
            {
                string defName = null; string stuff = null;
                bool rangedPrimary = false;
                switch (arc.id)
                {
                    case "Sword":
                        defName = "MeleeWeapon_LongSword"; stuff = "Plasteel"; break;
                    case "Warlord": case "Warmage":
                        defName = "MeleeWeapon_LongSword"; stuff = "Plasteel"; break;
                    case "Stormcaller":
                        defName = "Gun_ChargeRifle"; rangedPrimary = true; break;
                    case "Archer":
                        defName = "Gun_SniperRifle"; rangedPrimary = true; break;
                    case "Magic": case "Voice":
                        defName = "Gun_ChargeRifle"; rangedPrimary = true; break;
                    default:
                        // Origin: committed to no path and short of none. Armed by the
                        // build own lean, so the weapon still describes the pawn.
                        var oComp = IsekaiComponent.GetCached(rival);
                        bool leansRanged = oComp?.stats != null && oComp.stats.dexterity > oComp.stats.strength;
                        defName = leansRanged ? "Gun_ChargeRifle" : "MeleeWeapon_LongSword";
                        if (!leansRanged) stuff = "Plasteel";
                        rangedPrimary = leansRanged;
                        break;
                }

                if (defName != null)
                {
                    var weapon = MakeQuality(defName, stuff, q) as ThingWithComps;
                    if (weapon != null)
                    {
                        Enchant(weapon, t, isWeapon: true, isPrimary: true);
                        rival.equipment?.DestroyAllEquipment();
                        rival.equipment?.AddEquipment(weapon);
                        Compatibility.SimpleSidearmsCompatibility.InformAddedPrimary(rival, weapon);
                    }
                }

                // Every ranged rival carries a blade for the moment the champion closes
                // in; melee rivals fight with what they came with; the monk carries
                // nothing. Registered with Simple Sidearms so it is actually drawn.
                if (rangedPrimary)
                {
                    var blade = MakeQuality("MeleeWeapon_Gladius", "Plasteel", q);
                    if (blade != null)
                    {
                        Enchant(blade, t, isWeapon: true, isPrimary: false);
                        Compatibility.SimpleSidearmsCompatibility.GiveSidearm(rival, blade);
                    }
                }

                DressForDuel(rival, t, q);
            }
            catch { /* the kind own gear is an acceptable fallback */ }
        }

        private static Thing MakeQuality(string defName, string stuff, QualityCategory q)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null) return null;
            ThingDef stuffDef = stuff != null ? DefDatabase<ThingDef>.GetNamedSilentFail(stuff)
                              : def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
            Thing thing = ThingMaker.MakeThing(def, stuffDef);
            thing.TryGetComp<CompQuality>()?.SetQuality(q, ArtGenerationContext.Outsider);
            return thing;
        }

        /// <summary>
        /// Strip the kind faction clothes and dress to the tier, core defs only: Saint
        /// and King in synthread and flak with an advanced helmet, Emperor and God in
        /// marine armour. Every piece takes the tier quality, so the kit doubles as the
        /// loot the stake letter promises.
        /// </summary>
        private static void DressForDuel(Pawn rival, TitleTier t, QualityCategory q)
        {
            if (rival.apparel == null) return;
            rival.apparel.DestroyAll();

            // Third field marks the ARMOUR pieces: those get refined and runed; the
            // clothes underneath stay plain cloth, the way a real forge-fed colonist's
            // wardrobe looks.
            string[] kit = t >= TitleTier.Emperor
                ? new[] { "Apparel_BasicShirt|Synthread|", "Apparel_Pants|Synthread|",
                          "Apparel_PowerArmor||armor", "Apparel_PowerArmorHelmet||armor" }
                : new[] { "Apparel_BasicShirt|Synthread|", "Apparel_Pants|Synthread|",
                          "Apparel_FlakVest||armor", "Apparel_FlakPants||armor",
                          "Apparel_AdvancedHelmet||armor", "Apparel_Duster|Synthread|" };

            foreach (string entry in kit)
            {
                string[] halves = entry.Split(new char[] { (char)124 });
                if (!(MakeQuality(halves[0], halves[1].Length > 0 ? halves[1] : null, q) is Apparel item)) continue;
                if (halves.Length > 2 && halves[2] == "armor")
                    Enchant(item, t, isWeapon: false, isPrimary: true);
                if (ApparelUtility.HasPartsToWear(rival, item.def))
                    rival.apparel.Wear(item, dropReplacedApparel: false);
                else item.Destroy();
            }
        }

        /// <summary>Weapon rune pools, flavoured but not per-archetype-rigid; picks are distinct.</summary>
        private static readonly string[] MeleeRunePool =
            { "Isekai_RuneDef_Sharpness", "Isekai_RuneDef_Fury", "Isekai_RuneDef_Havoc",
              "Isekai_RuneDef_Vampirism", "Isekai_RuneDef_Thunder" };
        private static readonly string[] RangedRunePool =
            { "Isekai_RuneDef_Precision", "Isekai_RuneDef_Flame", "Isekai_RuneDef_Frost",
              "Isekai_RuneDef_Thunder", "Isekai_RuneDef_Sharpness" };
        private static readonly string[] ArmorRunePool =
            { "Isekai_RuneDef_Fortitude", "Isekai_RuneDef_Warding", "Isekai_RuneDef_Vitality",
              "Isekai_RuneDef_Bulwark", "Isekai_RuneDef_Resistance", "Isekai_RuneDef_Swiftness" };

        /// <summary>
        /// Put the rival's gear through the mod's own Forge progression: refinement level
        /// and socketed runes on the CompForgeEnhancement every weapon and apparel def
        /// already carries. A Saint's kit should look like it has BEEN to the forge, and
        /// the whole point of the mirror is that the rival fights with the same systems
        /// the champion does.
        ///
        /// Scaled to the contested tier along the mod's own loot ladder (runes reach rank
        /// IV at SS-grade content and V at SSS): Saint +4 with rank-II runes, King +6 with
        /// rank III, Emperor +8 with rank IV, God +10 with rank-V runes and a third armour
        /// rune. Sidearms and armour refine a step or two behind the primary, the way a
        /// real colonist prioritises their main weapon. Since all of it drops with the
        /// body, this is also the only place the mod hands out ready-runed gear, which is
        /// exactly the kind of prize a yearly death duel should pay.
        /// </summary>
        private static void Enchant(Thing thing, TitleTier t, bool isWeapon, bool isPrimary)
        {
            // Part of the stake from here on (see stakeThings).
            Get()?.stakeThings.Add(thing);

            try
            {
                var comp = thing.TryGetComp<Forge.CompForgeEnhancement>();
                if (comp == null) return;

                int refine = t >= TitleTier.God ? 10 : t >= TitleTier.Emperor ? 8
                           : t >= TitleTier.King ? 6 : 4;
                if (!isWeapon) refine -= 2;          // armour trails the blade
                else if (!isPrimary) refine -= 3;    // the backup is kept honest, not pampered
                comp.refinementLevel = Mathf.Clamp(refine, 1, 10);

                int runeRank = t >= TitleTier.God ? 5 : t >= TitleTier.Emperor ? 4
                             : t >= TitleTier.King ? 3 : 2;
                int runeCount = isWeapon
                    ? (isPrimary && t >= TitleTier.King ? 2 : 1)
                    : (t >= TitleTier.God ? 3 : t >= TitleTier.King ? 2 : 1);

                string[] pool = isWeapon
                    ? (thing.def.IsRangedWeapon ? RangedRunePool : MeleeRunePool)
                    : ArmorRunePool;

                var picks = new List<string>();
                var candidates = new List<string>(pool);
                for (int i = 0; i < runeCount && candidates.Count > 0; i++)
                {
                    string pick = candidates[Rand.Range(0, candidates.Count)];
                    candidates.Remove(pick);
                    if (DefDatabase<Forge.RuneDef>.GetNamedSilentFail(pick) != null)
                        picks.Add(pick);
                }

                comp.appliedRuneDefNames.Clear();
                comp.appliedRuneRanks.Clear();
                int slots = comp.MaxRuneSlots;
                foreach (string rune in picks)
                {
                    if (comp.appliedRuneDefNames.Count >= slots) break;
                    comp.appliedRuneDefNames.Add(rune);
                    comp.appliedRuneRanks.Add(runeRank);
                }

                // THE POINTS MUST FOLLOW THE CEILING. ThingMaker filled HitPoints against
                // the BASE MaxHitPoints at creation; the refinement level and any
                // Fortitude rune just multiplied that maximum (x4.7 at +8, x6.5 at +10),
                // so without this line the gear spawns at a fraction of its own condition
                // bar. A God rival's marine armour arrived at ~21% and every duel ended
                // with the loot shredded, which read as "reinforcement does nothing".
                // NOT thing.MaxHitPoints: that property caches for 10 ticks, and
                // ThingMaker's PostMake seeded the cache with the base maximum this same
                // tick, so it handed back the unrefined number and the gear stayed short.
                Forge.ForgeUtility.FillToMaxCondition(thing);
            }
            catch { /* plain gear is an acceptable fallback */ }
        }

        // ── The state machine ───────────────────────────────────────────────────

        private void TickStateMachine(int now)
        {
            try
            {
                if (state == (int)DuelState.None) return;

                // The site itself vanished (dev tools, another mod): fold up quietly.
                if (site == null || site.Destroyed) { Cleanup(); return; }

                if (state == (int)DuelState.Concluded)
                {
                    if (!site.HasMap) { site.Destroy(); Cleanup(); }
                    return;
                }

                // Champion gone before it ever happened: the challenge dies with them.
                if (champion == null || champion.Dead || champion.Destroyed)
                {
                    if (state == (int)DuelState.Pending && !challengerSpawned)
                    {
                        Withdraw(silent: true);
                        return;
                    }
                }

                if (state == (int)DuelState.Pending)
                {
                    if (!site.HasMap)
                    {
                        if (now > deadlineTick) Withdraw(silent: false);
                        return;
                    }
                    HandleArrival(site.Map);
                    return;
                }

                if (state == (int)DuelState.Fighting)
                    TickFight(site.HasMap ? site.Map : null);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Isekai Leveling] Title duel tick failed: {ex.Message}");
            }
        }

        /// <summary>Player pawns that count against "come alone": colonists and their mechs, never animals.</summary>
        private static List<Pawn> CountedPlayerPawns(Map map)
        {
            var result = new List<Pawn>();
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p?.Faction == null || p.Faction != Faction.OfPlayer) continue;
                if (p.IsPrisoner) continue;
                if (p.RaceProps == null) continue;
                if (p.RaceProps.Humanlike || p.RaceProps.IsMechanoid) result.Add(p);
            }
            return result;
        }

        private void HandleArrival(Map map)
        {
            var present = CountedPlayerPawns(map);
            if (present.Count == 0) return;   // map opened, pawns not entered yet

            if (present.Count > 1)
            {
                // Never spawn the challenger at all: with no body and no stake on the map,
                // there is nothing for a war party to collect.
                Find.LetterStack.ReceiveLetter(
                    "Isekai_Duel_Void_Label".Translate(),
                    "Isekai_Duel_Void_Company".Translate(
                        champion.Named("CHAMPION"), challenger.Named("CHALLENGER")),
                    LetterDefOf.NegativeEvent, champion);
                Conclude();
                return;
            }

            if (present[0] != champion)
            {
                Find.LetterStack.ReceiveLetter(
                    "Isekai_Duel_Void_Label".Translate(),
                    "Isekai_Duel_Void_WrongChampion".Translate(
                        champion.Named("CHAMPION"), challenger.Named("CHALLENGER"),
                        present[0].Named("ARRIVED")),
                    LetterDefOf.NegativeEvent, present[0]);
                Conclude();
                return;
            }

            SpawnChallenger(map);
        }

        private void SpawnChallenger(Map map)
        {
            if (challenger == null || challenger.Dead) { Conclude(); return; }

            IntVec3 cell;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out cell, map, CellFinder.EdgeRoadChance_Neutral))
                if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && !c.Fogged(map),
                        map, CellFinder.EdgeRoadChance_Ignore, out cell))
                    cell = map.Center;

            if (challenger.IsWorldPawn()) Find.WorldPawns.RemovePawn(challenger);
            if (!SafeSpawn.TrySpawn(challenger, cell, map, Rot4.Random))
            {
                // Another mod's code broke the rival as he was placed: no duel to fight.
                challenger = null;
                Conclude();
                return;
            }

            // Same no-flee assault lord the bounty targets use: a duel to the death is a
            // duel where nobody times out and walks away.
            LordMaker.MakeNewLord(challenger.Faction,
                new LordJob_AssaultColony(challenger.Faction,
                    canKidnap: false, canTimeoutOrFlee: false, sappers: false,
                    useAvoidGridSmart: false, canSteal: false),
                map, new[] { challenger });

            challengerSpawned = true;
            state = (int)DuelState.Fighting;
            // Transient counters from an earlier duel must not eat this one's grace.
            championAbsentChecks = 0;
            challengerAbsentChecks = 0;

            Messages.Message("Isekai_Duel_ChallengerArrives".Translate(
                challenger.Named("CHALLENGER")), challenger, MessageTypeDefOf.ThreatBig);
        }

        private void TickFight(Map map)
        {
            if (map == null)
            {
                // The site map closed mid-duel: the champion pulled out. Forfeit.
                if (champion != null && !champion.Dead) Defeat(forfeit: true);
                else Conclude();
                return;
            }

            // Reinforcements mid-duel void the honour terms: the stake is withdrawn and the
            // challenger leaves. Killing them on the way out is murder, not victory, and
            // pays nothing.
            if (CountedPlayerPawns(map).Count > 1 && challenger != null && challenger.Spawned
                && !challenger.Dead && !challenger.Downed)
            {
                StripStake();
                SendChallengerAway(map);
                Find.LetterStack.ReceiveLetter(
                    "Isekai_Duel_Void_Label".Translate(),
                    "Isekai_Duel_Void_Reinforced".Translate(
                        champion.Named("CHAMPION"), challenger.Named("CHALLENGER")),
                    LetterDefOf.NegativeEvent, challenger);
                Conclude();
                return;
            }

            // Victory: the challenger can no longer contest. Dead or downed both count;
            // whether a downed rival is finished is the champion's own story.
            if (challenger == null || challenger.Dead || challenger.Destroyed || challenger.Downed)
            {
                // This runs every 250 ticks. Reinforcements that arrived and dropped the
                // challenger between two passes never met the test above, and the duel
                // paid out as a clean win with the stake on the body.
                if (challenger != null && CountedPlayerPawns(map).Count > 1)
                {
                    StripStake();
                    Find.LetterStack.ReceiveLetter(
                        "Isekai_Duel_Void_Label".Translate(),
                        "Isekai_Duel_Void_Reinforced".Translate(
                            champion.Named("CHAMPION"), challenger.Named("CHALLENGER")),
                        LetterDefOf.NegativeEvent, challenger);
                    Conclude();
                    return;
                }
                Victory();
                return;
            }

            // A null reference here means the pawn object itself is gone (not merely dead);
            // there is nobody to write a letter about, so just fold up.
            if (champion == null) { SendChallengerAway(map); Conclude(); return; }

            if (champion.Dead)
            {
                ChampionSlain(map);
                return;
            }

            if (champion.Downed)
            {
                Defeat(forfeit: false);
                return;
            }

            // Challenger gone from the field undefeated. Victory needs a dead or downed
            // rival, so without this a rival skipped or carried away left the duel stuck
            // in Fighting: no outcome, no new challenge ever rolled, and the champion's
            // only way out was walking off and eating a forfeit. Same holding-chain test
            // and two-strike grace as the champion's check below, so a leap or a skip
            // that lands back on the field is forgiven.
            bool rivalGone = !challenger.SpawnedOrAnyParentSpawned || challenger.MapHeld != map;
            if (!rivalGone)
            {
                challengerAbsentChecks = 0;
            }
            else if (++challengerAbsentChecks >= 2)
            {
                Find.LetterStack.ReceiveLetter(
                    "Isekai_Duel_Void_Label".Translate(),
                    "Isekai_Duel_Void_ChallengerLeft".Translate(
                        champion.Named("CHAMPION"), challenger.Named("CHALLENGER")),
                    LetterDefOf.NeutralEvent, champion);
                Conclude();
                return;
            }

            // Champion truly gone from the marked ground with the duel unresolved.
            //
            // Judged by the HOLDING CHAIN, not by Spawned: any ability that launches the
            // pawn (VPE's Warlord leap, jump packs, anything built on PawnFlyer) DESPAWNS
            // the pawn for the flight and carries it inside a spawned flyer thing. During
            // the arc, Spawned is false and Map is null while the pawn is very much still
            // on the field, and the first build of this check forfeited a live duel over
            // exactly that. SpawnedOrAnyParentSpawned and MapHeld walk the holder chain,
            // so a pawn in a flyer, a carrier or any other on-map container still counts
            // as present.
            //
            // The two-strike grace covers teleports that hold the pawn NOWHERE for a few
            // ticks mid-transit: one missed check (~4 seconds) is forgiven, two in a row
            // is a real exit. A genuine departure (caravan reform, walked off the edge)
            // persists and still forfeits, just one check later.
            bool gone = !champion.SpawnedOrAnyParentSpawned || champion.MapHeld != map;
            if (!gone)
            {
                championAbsentChecks = 0;
            }
            else if (++championAbsentChecks >= 2)
            {
                Defeat(forfeit: true);
            }
        }

        /// <summary>
        /// Consecutive state-machine passes the champion has been absent from the duel
        /// map's holding chain. Transient by design: not scribed, because a save mid-grace
        /// simply restarts the count and forgives one extra check on load.
        /// </summary>
        private int championAbsentChecks;

        /// <summary>The challenger's twin of championAbsentChecks; transient for the same reason.</summary>
        private int challengerAbsentChecks;

        // ── Outcomes ────────────────────────────────────────────────────────────

        private void Victory()
        {
            if (champion != null && !champion.Dead)
                IsekaiMoods.Gain(champion, "Isekai_DuelVictory");

            Find.LetterStack.ReceiveLetter(
                "Isekai_Duel_Victory_Label".Translate(),
                "Isekai_Duel_Victory_Text".Translate(
                    champion.Named("CHAMPION"), challenger.Named("CHALLENGER"),
                    silverStake.Named("SILVER")),
                LetterDefOf.PositiveEvent,
                challenger != null && challenger.SpawnedOrAnyParentSpawned ? (LookTargets)challenger : champion);
            Conclude();
        }

        private void Defeat(bool forfeit)
        {
            if (champion != null && !champion.Dead)
                IsekaiMoods.Gain(champion, "Isekai_DuelDefeat");

            if (!forfeit && champion != null && !champion.Dead)
                MercyTend(champion);

            Map map = site != null && site.HasMap ? site.Map : null;
            if (map != null) SendChallengerAway(map);

            Find.LetterStack.ReceiveLetter(
                "Isekai_Duel_Defeat_Label".Translate(),
                (forfeit ? "Isekai_Duel_Forfeit_Text" : "Isekai_Duel_Defeat_Text").Translate(
                    champion.Named("CHAMPION"), challenger.Named("CHALLENGER")),
                LetterDefOf.NegativeEvent, champion);
            Conclude();
        }

        private void ChampionSlain(Map map)
        {
            if (map != null) SendChallengerAway(map);
            Find.LetterStack.ReceiveLetter(
                "Isekai_Duel_Slain_Label".Translate(),
                "Isekai_Duel_Slain_Text".Translate(
                    champion.Named("CHAMPION"), challenger.Named("CHALLENGER")),
                LetterDefOf.Death, champion);
            Conclude();
        }

        private void Withdraw(bool silent)
        {
            // Letting the deadline pass has to cost something, or ducking the fight is
            // strictly the better play: a duel risks a downing or a death, and until now
            // refusing one risked nothing at all.
            //
            // ONLY the non-silent path. `silent` marks the two cases where nobody chose
            // anything: a champion who died before the meeting, and AbortCurrent from dev
            // tools or cleanup. Walking away mid-duel is already covered elsewhere, by
            // Defeat(forfeit: true), and takes the full defeat thought.
            //
            // Staged by the contested rung, so the penalty is mild for a Saint and worse
            // than losing from King up. Stage index is TitleTier - 3, and TryDailyRoll
            // gates on FirstDisciplineTier (Saint), so this cannot go negative.
            if (!silent && champion != null && !champion.Dead)
            {
                int stage = Mathf.Clamp(tier - (int)IsekaiBuildTitles.FirstDisciplineTier, 0, 3);
                IsekaiMoods.Gain(champion, "Isekai_DuelIgnored", stage);
            }

            if (!silent && champion != null && !champion.Dead)
                Find.LetterStack.ReceiveLetter(
                    "Isekai_Duel_Withdrawn_Label".Translate(),
                    "Isekai_Duel_Withdrawn_Text".Translate(
                        champion.Named("CHAMPION"), challenger.Named("CHALLENGER")),
                    LetterDefOf.NeutralEvent, champion);

            if (challenger != null && !challenger.Spawned)
            {
                // Was held alive only for this duel; hand him back to the world pawn pool
                // and let the game decide whether he is worth keeping.
                if (challenger.IsWorldPawn())
                {
                    Find.WorldPawns.RemovePawn(challenger);
                    Find.WorldPawns.PassToWorld(challenger, PawnDiscardDecideMode.Decide);
                }
            }
            Conclude();
        }

        /// <summary>
        /// The duel was a mercy, not a murder: staunch the champion's bleeding before the
        /// victor leaves, so "defeated ten tiles from home" does not quietly become
        /// "bled out alone ten tiles from home".
        /// </summary>
        private static void MercyTend(Pawn pawn)
        {
            try
            {
                var hediffs = pawn.health?.hediffSet?.hediffs;
                if (hediffs == null) return;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (hediffs[i] is Hediff_Injury inj && inj.Bleeding)
                        inj.Tended(0.5f, 1f);
                }
            }
            catch { }
        }

        /// <summary>
        /// Withdraws everything the stake promised: the silver, and the kit's enchantment.
        /// The gear itself stays (a rival does not walk off naked), but as plain gear: a
        /// voided duel "pays nothing", and killing the rival on the way out used to yield
        /// the refined, runed kit the stake letter advertised.
        /// </summary>
        private void StripStake()
        {
            try
            {
                var inv = challenger?.inventory?.innerContainer;
                if (inv != null)
                {
                    var silvers = inv.Where(th => th?.def == ThingDefOf.Silver).ToList();
                    foreach (Thing sil in silvers) { inv.Remove(sil); sil.Destroy(); }
                }

                var worn = challenger?.apparel?.WornApparel;
                if (worn != null)
                    for (int i = 0; i < worn.Count; i++) Disenchant(worn[i]);
                Disenchant(challenger?.equipment?.Primary);
            }
            catch { }

            // The pass above only reaches what he still carries (and is all there is for a
            // duel begun before the list existed). This one follows the stake itself.
            for (int i = stakeThings.Count - 1; i >= 0; i--)
            {
                Thing thing = stakeThings[i];
                try
                {
                    if (thing == null || thing.Destroyed) continue;
                    if (thing.def == ThingDefOf.Silver) thing.Destroy();
                    else Disenchant(thing);
                }
                catch { }
            }
            stakeThings.Clear();
        }

        private static void Disenchant(Thing thing)
        {
            var comp = thing?.TryGetComp<Forge.CompForgeEnhancement>();
            if (comp == null || (comp.refinementLevel <= 0 && comp.appliedRuneDefNames.Count == 0)) return;

            // Refinement and Fortitude runes raise the maximum: keep the condition, not the points.
            int maxBefore = Forge.ForgeUtility.LiveMaxHitPoints(thing);
            float condition = maxBefore > 0 ? (float)thing.HitPoints / maxBefore : 1f;

            comp.refinementLevel = 0;
            comp.appliedRuneDefNames.Clear();
            comp.appliedRuneRanks.Clear();

            if (thing.def.useHitPoints)
            {
                int maxAfter = Forge.ForgeUtility.LiveMaxHitPoints(thing);
                thing.HitPoints = Mathf.Clamp(Mathf.RoundToInt(maxAfter * condition), 1, maxAfter);
            }
        }

        private void SendChallengerAway(Map map)
        {
            try
            {
                if (challenger == null || challenger.Dead || !challenger.Spawned) return;
                challenger.GetLord()?.Notify_PawnLost(challenger, PawnLostCondition.ForcedToJoinOtherLord);
                LordMaker.MakeNewLord(challenger.Faction, new LordJob_ExitMapBest(), map, new[] { challenger });
            }
            catch { }
        }

        private void Conclude()
        {
            if (champion != null)
                cooldownUntil[champion.thingIDNumber] =
                    Find.TickManager.TicksGame + PerPawnCooldownDays * 60000;

            // The site is only destroyed once its map is closed; the hunts' caravan-safety
            // rule. Concluded state waits for that in the tick.
            state = (int)DuelState.Concluded;
            if (site != null && !site.Destroyed && !site.HasMap)
            {
                site.Destroy();
                Cleanup();
            }
        }

        private void Cleanup()
        {
            state = (int)DuelState.None;
            champion = null;
            challenger = null;
            site = null;
            challengerSpawned = false;
            silverStake = 0;
            stakeThings.Clear();
            archetypeId = null;
            tier = 0;
        }

        private void DiscardChallenger(Pawn p)
        {
            try
            {
                if (p == null) return;
                if (p.IsWorldPawn()) Find.WorldPawns.RemovePawn(p);
                if (!p.Destroyed) p.Destroy();
            }
            catch { }
        }

        // ── The letter ──────────────────────────────────────────────────────────

        private void SendChallengeLetter(Pawn champ, Pawn rival, IsekaiBuildTitles.Archetype arc,
                                         TitleTier t, IsekaiComponent comp)
        {
            string title = IsekaiBuildTitles.NameFor(arc, t);

            // Which intro: the colony's first duel ever, this pawn's first, or another in a
            // string of them. A freshly won title gets its own line on top.
            string introKey = totalDuels == 0 ? "Isekai_Duel_Intro_ColonyFirst"
                             : DuelsFor(champ) == 0 ? "Isekai_Duel_Intro_PawnFirst"
                             : "Isekai_Duel_Intro_Repeat";
            string intro = introKey.Translate(champ.Named("CHAMPION"), title.Named("TITLE"));

            if (comp != null && comp.titleTierChangedTick > 0
                && Find.TickManager.TicksGame - comp.titleTierChangedTick < FreshTitleTicks)
            {
                intro += "\n\n" + "Isekai_Duel_Intro_FreshTitle".Translate(
                    champ.Named("CHAMPION"), title.Named("TITLE"));
            }

            string whyKey = t >= TitleTier.God ? "Isekai_Duel_Why_God"
                          : t >= TitleTier.Emperor ? "Isekai_Duel_Why_Emperor"
                          : t >= TitleTier.King ? "Isekai_Duel_Why_King"
                          : "Isekai_Duel_Why_Saint";
            string why = whyKey.Translate(
                champ.Named("CHAMPION"), rival.Named("CHALLENGER"), title.Named("TITLE"));

            // The archetype's signature: how a challenge from THIS discipline arrives.
            string sigKey = "Isekai_Duel_Sig_" + arc.id;
            string sig = sigKey.CanTranslate()
                ? sigKey.Translate(champ.Named("CHAMPION"), rival.Named("CHALLENGER"))
                : (string)"Isekai_Duel_Sig_Default".Translate(rival.Named("CHALLENGER"));

            string rules = "Isekai_Duel_Rules".Translate(
                champ.Named("CHAMPION"), silverStake.Named("SILVER"),
                ChallengeDays.Named("DAYS"));

            string text = intro + "\n\n" + why + "\n\n" + sig + "\n\n" + rules;

            Find.LetterStack.ReceiveLetter(
                "Isekai_Duel_Challenge_Label".Translate(title.Named("TITLE")),
                text, LetterDefOf.ThreatSmall, new LookTargets(site));
        }
    }
}
