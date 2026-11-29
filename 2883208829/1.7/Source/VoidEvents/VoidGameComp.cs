using System;
using System.Collections.Generic;
using System.Linq;
using Enlist;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace VoidEvents
{
    public class VoidGameComp : GameComponent
    {
        // How often the (cheap, but not free) world-level checks run. Every timer below compares against a tick
        // value with >=, so a one second granularity is invisible to the player.
        private const int CheckIntervalTicks = 60;

        public bool voidVisited;
        public int voidPrisonerReleaseDeadlineTicks = -1;
        public int lastVoidPrisonerReleaseDemandsTicks = -1;
        public int voidPrisonerReleaseRaidIndex = -1;
        public int tickToNextBaseConversion = 0;
        public Dictionary<Map, int> voidReinforcementsToSend;
        public List<Settlement> newVoidBases;
        private int prevDay;
        public bool isPermanentEnemy;
        public int neutralUntilTicks = -1;
        public bool enlistedAlready;
        public int defencePactProtocolTicks = -1;
        public int frenemyProtocolTicks = -1;
        public bool declinedBeg;

        private Faction cachedVoidFaction;
        private List<Map> workMaps;
        private List<int> workInts;

        public VoidGameComp()
        {
            PreInit();
        }

        public VoidGameComp(Game game)
        {
            PreInit();
        }

        public void PreInit()
        {
            voidReinforcementsToSend = voidReinforcementsToSend ?? new Dictionary<Map, int>();
            newVoidBases = newVoidBases ?? new List<Settlement>();
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            OnGameReady();
        }

        public override void StartedNewGame()
        {
            base.StartedNewGame();
            OnGameReady();
            tickToNextBaseConversion = Find.TickManager.TicksAbs + new IntRange(7 * GenDate.TicksPerDay, 30 * GenDate.TicksPerDay).RandomInRange;
        }

        private void OnGameReady()
        {
            PreInit();
            cachedVoidFaction = null;
            VoidGarrison.Reset();
            VoidTactics.Reset();
            CheckPermanentEnemyStatus();
        }

        private void CheckPermanentEnemyStatus()
        {
            VoidDefOf.RH_VOID.permanentEnemy = !IsEnlistedToVoid() && isPermanentEnemy;
        }

        /// <summary>The V.O.I.D. faction of this game, created on the fly if the mod was added to an existing save.</summary>
        private Faction VoidFaction
        {
            get
            {
                if (cachedVoidFaction == null || cachedVoidFaction.def != VoidDefOf.RH_VOID)
                {
                    cachedVoidFaction = Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID);
                    if (cachedVoidFaction == null)
                    {
                        cachedVoidFaction = FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(VoidDefOf.RH_VOID));
                        Find.FactionManager.Add(cachedVoidFaction);
                    }
                }
                return cachedVoidFaction;
            }
        }

        public static bool IsEnlistedToVoid()
        {
            Faction voidFaction = Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID);
            if (voidFaction == null)
            {
                return false;
            }
            foreach (var enlistOption in voidFaction.GetEnlistOptions())
            {
                if (WorldEnlistTracker.Instance.EnlistedTo(voidFaction, enlistOption))
                {
                    return true;
                }
            }
            return false;
        }

        public override void GameComponentTick()
        {
            int ticksGame = Find.TickManager.TicksGame;
            if (ticksGame % CheckIntervalTicks != 0)
            {
                return;
            }

            Faction voidFaction = VoidFaction;
            Map localMap = Find.AnyPlayerHomeMap;

            // Each step runs on its own: one that fails (a raid another mod's patch breaks, say) must neither stop
            // the others nor repeat its error every second for the rest of the session.
            if (VoidSettings.EnableVoidExpansion)
            {
                Guarded("base conversion", () => TickBaseConversion(voidFaction));
                Guarded("reinforcements", () => TickReinforcements(voidFaction));
            }
            Guarded("prisoner release", () => TickPrisonerRelease(voidFaction, ticksGame));
            if (localMap != null)
            {
                Guarded("new bases", () => TickNewBases(voidFaction, localMap));
            }
            if (VoidSettings.EnableVoidContact && ticksGame % GenDate.TicksPerHour < CheckIntervalTicks)
            {
                Guarded("contact", () => TickContact(voidFaction, localMap));
            }
            Guarded("timers", () => TickTimers(voidFaction, ticksGame));
        }

        private static readonly Dictionary<string, int> failures = new Dictionary<string, int>();

        private static void Guarded(string step, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failures.TryGetValue(step, out int count);
                failures[step] = ++count;
                // The first failure of a step is reported in full, and then only now and again as a reminder.
                if (count == 1 || count % 300 == 0)
                {
                    Log.Error("[V.O.I.D.] The " + step + " step failed (" + count + " time" + (count == 1 ? "" : "s") + " so far). It will be tried again next time; the rest of the mod is unaffected.\n" + ex);
                }
            }
        }

        private void TickBaseConversion(Faction voidFaction)
        {
            if (Find.TickManager.TicksAbs <= tickToNextBaseConversion)
            {
                return;
            }
            tickToNextBaseConversion = Find.TickManager.TicksAbs + new IntRange(5 * GenDate.TicksPerDay, 16 * GenDate.TicksPerDay).RandomInRange;

            Settlement voidBase = null;
            var candidates = new List<Settlement>();
            foreach (var settlement in Find.WorldObjects.SettlementBases)
            {
                if (settlement.Faction == voidFaction)
                {
                    voidBase = voidBase ?? settlement;
                }
                else if (settlement.Faction.def != Faction.OfPlayer.def)
                {
                    candidates.Add(settlement);
                }
            }
            if (candidates.Count == 0)
            {
                return;
            }

            // Without any base of its own V.O.I.D. takes over a random settlement, otherwise the closest one.
            Settlement toConvert = voidBase == null
                ? candidates.RandomElement()
                : candidates.MinBy(x => Find.WorldGrid.ApproxDistanceInTiles(voidBase.Tile, x.Tile));
            ConvertSettlement(toConvert, voidFaction);
        }

        private void TickReinforcements(Faction voidFaction)
        {
            if (voidReinforcementsToSend.Count == 0)
            {
                return;
            }
            // Enumerate a copy of the keys: the loop rewrites the timers (which breaks enumerating the dictionary
            // itself) and drops entries for maps that no longer exist.
            foreach (Map map in voidReinforcementsToSend.Keys.ToList())
            {
                if (map == null || !Find.Maps.Contains(map))
                {
                    voidReinforcementsToSend.Remove(map);
                    continue;
                }
                if (Find.TickManager.TicksAbs < voidReinforcementsToSend[map] || map.ParentFaction == Faction.OfPlayer)
                {
                    continue;
                }
                IncidentParms parms = new IncidentParms
                {
                    target = map,
                    points = StorytellerUtility.DefaultThreatPointsNow(Find.World),
                    faction = voidFaction
                };
                IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
                voidReinforcementsToSend[map] = Find.TickManager.TicksAbs + new IntRange(GenDate.TicksPerHour * 2, GenDate.TicksPerHour * 3).RandomInRange;
            }
        }

        private void TickPrisonerRelease(Faction voidFaction, int ticksGame)
        {
            var demand = VoidDefOf.VoidPrisonerReleaseDemand;
            if (voidPrisonerReleaseDeadlineTicks > 0)
            {
                if (ticksGame < voidPrisonerReleaseDeadlineTicks)
                {
                    return;
                }
                Map map = Find.Maps.FirstOrDefault(m => m.mapPawns.PrisonersOfColony.Any(p => p.Faction == voidFaction));
                if (map != null)
                {
                    if (voidPrisonerReleaseRaidIndex == demand.raids.Count)
                    {
                        voidPrisonerReleaseDeadlineTicks = -1;
                        voidPrisonerReleaseRaidIndex = -1;
                    }
                    else
                    {
                        // Move on before the raid is generated, so a raid that throws cannot be started again every second.
                        var raid = demand.raids[voidPrisonerReleaseRaidIndex];
                        voidPrisonerReleaseRaidIndex++;
                        voidPrisonerReleaseDeadlineTicks += demand.raidIntervalTicks;
                        raid.GenerateThreat(map);
                    }
                }
                else
                {
                    Find.LetterStack.ReceiveLetter(demand.thankYouMessageTitle, demand.thankYouMessageText, LetterDefOf.PositiveEvent);
                    voidPrisonerReleaseDeadlineTicks = -1;
                    voidPrisonerReleaseRaidIndex = -1;
                }
                return;
            }

            bool cooledDown = lastVoidPrisonerReleaseDemandsTicks <= 0
                || ticksGame - lastVoidPrisonerReleaseDemandsTicks >= demand.prisonerReleaseDemandCooldownTicks;
            if (!cooledDown || ticksGame % GenDate.TicksPerHour >= CheckIntervalTicks)
            {
                return;
            }
            foreach (Map playerMap in Find.Maps)
            {
                if (!playerMap.IsPlayerHome)
                {
                    continue;
                }
                var prisoners = playerMap.mapPawns.SlavesAndPrisonersOfColonySpawned.Where(p => p.Faction == voidFaction).ToList();
                if (prisoners.Count > 0)
                {
                    Find.LetterStack.ReceiveLetter(demand.voidStartingTitle, demand.voidStartingText, LetterDefOf.NegativeEvent, prisoners);
                    voidPrisonerReleaseDeadlineTicks = ticksGame + demand.raidsAfterTicks;
                    voidPrisonerReleaseRaidIndex = 0;
                    lastVoidPrisonerReleaseDemandsTicks = ticksGame;
                }
            }
        }

        private void TickNewBases(Faction voidFaction, Map localMap)
        {
            if (!VoidSettings.EnableSpawnOfNewVoidBasesNearby || !VoidSettings.EnableVoidExpansion)
            {
                return;
            }
            int day = GenDate.DayOfYear(Find.TickManager.TicksAbs, Find.WorldGrid.LongLatOf(localMap.Tile).x);
            if (prevDay != day && day % 28 == 0)
            {
                newVoidBases.RemoveAll(x => x == null || x.Destroyed);
                if (newVoidBases.Count < VoidSettings.MaxAmountOfNewVoidBasesNearby
                    && Find.WorldObjects.SettlementBases.Any(x => x.Faction == voidFaction)
                    && TryFindNewSettlementTile(out int tile, 5, 7))
                {
                    Settlement settlement = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
                    settlement.SetFaction(voidFaction);
                    settlement.Tile = tile;
                    settlement.Name = SettlementNameGenerator.GenerateSettlementName(settlement);
                    Find.WorldObjects.Add(settlement);
                    newVoidBases.Add(settlement);
                }
            }
            prevDay = day;
        }

        private void TickContact(Faction voidFaction, Map localMap)
        {
            var parms = StorytellerUtility.DefaultParmsNow(VoidDefOf2.Void_Contact.category, localMap);
            parms.faction = voidFaction;
            parms.target = localMap;
            if (IncidentWorker_VoidContact.ShouldExecute(parms))
            {
                VoidDefOf2.Void_Contact.Worker.TryExecute(parms);
            }
        }

        private void TickTimers(Faction voidFaction, int ticksGame)
        {
            if (neutralUntilTicks != -1 && ticksGame >= neutralUntilTicks)
            {
                if (!IsEnlistedToVoid())
                {
                    SetVoidAsPermanentEnemy();
                    if (declinedBeg)
                    {
                        Find.LetterStack.ReceiveLetter("Void.Hostile_DeclinedBeg".Translate(), "Void.HostileDesc_DeclinedBeg".Translate(), LetterDefOf.ThreatBig);
                    }
                    else
                    {
                        Find.LetterStack.ReceiveLetter("Void.Hostile".Translate(), "Void.HostileDesc".Translate(), LetterDefOf.ThreatBig);
                    }
                }
                neutralUntilTicks = -1;
            }

            if (defencePactProtocolTicks != -1 && ticksGame >= defencePactProtocolTicks)
            {
                foreach (var faction in Find.FactionManager.AllFactions)
                {
                    if (faction == voidFaction || faction.def.naturalEnemy || faction.def.permanentEnemy)
                    {
                        continue;
                    }
                    if (voidFaction.GoodwillWith(faction) < 0)
                    {
                        voidFaction.ChangeRelation(0, faction);
                    }
                }
                Find.LetterStack.ReceiveLetter("Void.ProjectDefencePactInitiatedTitle".Translate(), "Void.ProjectDefencePactInitiatedText".Translate(), LetterDefOf.PositiveEvent);
                defencePactProtocolTicks = -1;
            }

            if (frenemyProtocolTicks != -1 && ticksGame >= frenemyProtocolTicks)
            {
                var factions = Find.FactionManager.AllFactions.Where(x => x != voidFaction).ToList();
                foreach (var faction in factions)
                {
                    if (faction.def.permanentEnemy)
                    {
                        continue;
                    }
                    foreach (var otherFaction in factions)
                    {
                        if (otherFaction != faction && otherFaction.GoodwillWith(faction) < 50)
                        {
                            faction.ChangeRelation(50, otherFaction);
                        }
                    }
                    if (voidFaction.GoodwillWith(faction) < 80)
                    {
                        voidFaction.ChangeRelation(80, faction);
                    }
                }
                Find.LetterStack.ReceiveLetter("Void.ProjectFrenemyInitiatedTitle".Translate(), "Void.ProjectFrenemyInitiatedText".Translate(), LetterDefOf.PositiveEvent);
                frenemyProtocolTicks = -1;
            }
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            // Planetary killer sites that ended up on an impassable tile are moved. (A site is of course allowed to
            // share its tile with itself, so this must not use the "tile is empty" check of IsValid.)
            foreach (var site in Find.WorldObjects.AllWorldObjects)
            {
                if (site.def == VoidDefOf.Void_PlanetaryKillerSite && !IncidentWorker_ActivateVoidPlanetaryKiller.IsPassable(site.Tile))
                {
                    int tile = IncidentWorker_ActivateVoidPlanetaryKiller.FindTileAtIceSheet();
                    if (tile >= 0)
                    {
                        site.Tile = tile;
                    }
                }
            }
        }

        public void SetVoidAsPermanentEnemy()
        {
            VoidFaction.ChangeRelation(-80);
            isPermanentEnemy = VoidDefOf.RH_VOID.permanentEnemy = true;
        }

        public static bool TryFindNewSettlementTile(out int tile, int minDist = 7, int maxDist = 27, bool allowCaravans = false, TileFinderMode tileFinderMode = TileFinderMode.Near, int nearThisTile = -1, bool exitOnFirstTileFound = false)
        {
            // NOTE (kept from the original): the "near a V.O.I.D. base" test looks at the player's home map, not at the
            // candidate tile, so it is the same for every candidate. It decides whether tiles reachable only across
            // impassable terrain may be used. Left as it was so new bases keep appearing where they always did.
            bool voidBaseNearHome = VoidSettlementNearby(Find.AnyPlayerHomeMap.Tile);

            int findTile(int root)
            {
                return TileFinder.TryFindPassableTileWithTraversalDistance(root, minDist, maxDist, out var result, (PlanetTile x) =>
                    !Find.WorldObjects.AnyWorldObjectAt(x) && TileFinder.IsValidTileForNewSettlement(x) && voidBaseNearHome,
                    ignoreFirstTilePassability: false, tileFinderMode, canTraverseImpassable: false, exitOnFirstTileFound)
                    ? result
                    : TileFinder.TryFindPassableTileWithTraversalDistance(root, minDist, maxDist, out result, (PlanetTile x) =>
                        !Find.WorldObjects.AnyWorldObjectAt(x) && TileFinder.IsValidTileForNewSettlement(x),
                        ignoreFirstTilePassability: false, tileFinderMode, canTraverseImpassable: true, exitOnFirstTileFound) ? result : (-1);
            }

            PlanetTile root2;
            if (nearThisTile != -1)
            {
                root2 = nearThisTile;
            }
            else if (!TileFinder.TryFindRandomPlayerTile(out root2, allowCaravans, (PlanetTile x) => findTile(x) != -1))
            {
                tile = -1;
                return false;
            }
            tile = findTile(root2);
            return tile != -1;
        }

        public static bool VoidSettlementNearby(int tile)
        {
            Faction voidFaction = Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID);
            foreach (var settlement in Find.WorldObjects.Settlements)
            {
                if (settlement.Faction == voidFaction && Find.WorldGrid.ApproxDistanceInTiles(settlement.Tile, tile) <= 5f)
                {
                    return true;
                }
            }
            return false;
        }

        public void ConvertSettlement(Settlement settlementToConvert, Faction voidFaction)
        {
            Faction defeatedFaction = settlementToConvert.Faction;
            Settlement settlement = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
            settlement.SetFaction(voidFaction);
            settlement.Tile = settlementToConvert.Tile;
            settlement.Name = settlementToConvert.Name;
            Find.WorldObjects.Add(settlement);
            Find.LetterStack.ReceiveLetter("Void.SettlementIsDefeated".Translate(), "Void.SettlementIsDefeatedDesc".Translate(settlementToConvert.Name, settlementToConvert.Faction.Named("FACTION")),
                VoidDefOf.Void_ThreatBig, settlement);
            settlementToConvert.Destroy();
            if (!Find.WorldObjects.SettlementBases.Any(x => x.Faction == defeatedFaction))
            {
                defeatedFaction.defeated = true;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tickToNextBaseConversion, "tickToNextBaseConversion");
            Scribe_Collections.Look(ref voidReinforcementsToSend, "voidReinforcementsToSend", LookMode.Reference, LookMode.Value, ref workMaps, ref workInts);
            Scribe_Collections.Look(ref newVoidBases, "newVoidBases", LookMode.Reference);
            Scribe_Values.Look(ref prevDay, "prevDay");
            Scribe_Values.Look(ref isPermanentEnemy, "isPermanentEnemy");
            Scribe_Values.Look(ref voidVisited, "voidVisited");
            Scribe_Values.Look(ref neutralUntilTicks, "neutralUntilTicks", -1);
            Scribe_Values.Look(ref enlistedAlready, "enlistedAlready");
            Scribe_Values.Look(ref voidPrisonerReleaseDeadlineTicks, "voidPrisonerReleaseDeadlineTicks", -1);
            Scribe_Values.Look(ref voidPrisonerReleaseRaidIndex, "voidPrisonerReleaseRaidIndex", -1);
            Scribe_Values.Look(ref lastVoidPrisonerReleaseDemandsTicks, "lastVoidPrisonerReleaseDemandsTicks", -1);
            Scribe_Values.Look(ref defencePactProtocolTicks, "defencePactProtocolTicks", -1);
            Scribe_Values.Look(ref frenemyProtocolTicks, "frenemyProtocolTicks", -1);
            Scribe_Values.Look(ref declinedBeg, "declinedBeg");
            PreInit();
        }
    }
}
