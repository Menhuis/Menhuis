using Enlist;
using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace VoidEvents
{
    public class VoidGameComp : GameComponent
    {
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
            if (voidReinforcementsToSend == null)
            {
                voidReinforcementsToSend = new Dictionary<Map, int>();
            }
            if (newVoidBases is null)
            {
                newVoidBases = new List<Settlement>();
            }
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            PreInit();
            CheckPermanentEnemyStatus();
        }

        public override void StartedNewGame()
        {
            base.StartedNewGame();
            PreInit();
            CheckPermanentEnemyStatus();
            tickToNextBaseConversion = Find.TickManager.TicksAbs + new IntRange(7 * GenDate.TicksPerDay, 30 * GenDate.TicksPerDay).RandomInRange;
        }

        private void CheckPermanentEnemyStatus()
        {
            VoidDefOf.RH_VOID.permanentEnemy = !IsEnlistedToVoid() && isPermanentEnemy;
        }

        public static bool IsEnlistedToVoid()
        {
            Faction voidFaction = Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID);
            foreach (var enlistOption in voidFaction.GetEnlistOptions())
            {
                if (WorldEnlistTracker.Instance.EnlistedTo(voidFaction, enlistOption))
                {
                    return true;
                }
            }
            return false;
        }

        public static Faction NewGeneratedFaction(FactionGeneratorParms parms)
        {
            FactionDef factionDef = parms.factionDef;
            parms.ideoGenerationParms.forFaction = factionDef;
            Faction faction = new Faction();
            faction.def = factionDef;
            faction.loadID = Find.UniqueIDsManager.GetNextFactionID();
            faction.colorFromSpectrum = FactionGenerator.NewRandomColorFromSpectrum(faction);
            faction.hidden = parms.hidden;
            if (factionDef.humanlikeFaction)
            {
                faction.ideos = new FactionIdeosTracker(faction);
                if (!faction.IsPlayer || !ModsConfig.IdeologyActive || !Find.GameInitData.startedFromEntry)
                {
                    faction.ideos.ChooseOrGenerateIdeo(parms.ideoGenerationParms);
                }
            }
            if (!factionDef.isPlayer)
            {
                if (factionDef.fixedName != null)
                {
                    faction.Name = factionDef.fixedName;
                }
                else
                {
                    string text = "";
                    for (int i = 0; i < 10; i++)
                    {
                        string text2 = NameGenerator.GenerateName(faction.def.factionNameMaker, Find.FactionManager.AllFactionsVisible.Select((Faction fac) => fac.Name));
                        if (text2.Length <= 20)
                        {
                            text = text2;
                        }
                    }
                    if (text.NullOrEmpty())
                    {
                        text = NameGenerator.GenerateName(faction.def.factionNameMaker, Find.FactionManager.AllFactionsVisible.Select((Faction fac) => fac.Name));
                    }
                    faction.Name = text;
                }
            }
            foreach (Faction item in Find.FactionManager.AllFactionsListForReading)
            {
                faction.TryMakeInitialRelationsWith(item);
            }
            faction.TryGenerateNewLeader();
            return faction;
        }

        public static bool debug = false;
        public override void GameComponentTick()
        {
            Faction voidFaction = Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID);
            if (voidFaction is null)
            {
                voidFaction = NewGeneratedFaction(new FactionGeneratorParms(VoidDefOf.RH_VOID));
                Find.FactionManager.Add(voidFaction);
            }
            Map localMap = Find.AnyPlayerHomeMap;
            if (debug)
            {
                if (localMap != null)
                {
                    var parms = StorytellerUtility.DefaultParmsNow(VoidDefOf2.Void_Contact.category, localMap);
                    parms.faction = voidFaction;
                    parms.target = localMap;
                    VoidDefOf2.Void_Contact.Worker.TryExecute(parms);
                }
                debug = false;
            }
            if (VoidSettings.EnableVoidExpansion)
            {
                if (Find.TickManager.TicksAbs > tickToNextBaseConversion)
                {
                    tickToNextBaseConversion = Find.TickManager.TicksAbs + new IntRange(5 * GenDate.TicksPerDay, 16 * GenDate.TicksPerDay).RandomInRange;
                    Settlement randomVoidBase = Find.WorldObjects.SettlementBases.Where(x => x.Faction == voidFaction).FirstOrDefault();
                    if (randomVoidBase == null)
                    {
                        Settlement settlementToConvert = Find.WorldObjects.SettlementBases.Where(x => x.Faction.def != Faction.OfPlayer.def
                            && x.Faction != voidFaction).InRandomOrder().FirstOrDefault();
                        if (settlementToConvert != null)
                        {
                            ConvertSettlement(settlementToConvert, voidFaction);
                        }
                    }
                    else
                    {
                        Settlement settlementToConvert = Find.WorldObjects.SettlementBases.Where(x => x.Faction.def != Faction.OfPlayer.def
                            && x.Faction != voidFaction).OrderBy(x => Find.WorldGrid.ApproxDistanceInTiles(randomVoidBase.Tile, x.Tile)).FirstOrDefault();
                        if (settlementToConvert != null)
                        {
                            ConvertSettlement(settlementToConvert, voidFaction);
                        }
                    }

                }
                if (voidReinforcementsToSend.Count > 0)
                {
                    foreach (KeyValuePair<Map, int> data in voidReinforcementsToSend)
                    {
                        if (Find.TickManager.TicksAbs >= data.Value)
                        {
                            if (data.Key.ParentFaction != Faction.OfPlayer)
                            {
                                IncidentParms parms = new IncidentParms
                                {
                                    target = data.Key,
                                    points = StorytellerUtility.DefaultThreatPointsNow(Find.World),
                                    faction = voidFaction
                                };
                                IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
                                voidReinforcementsToSend[data.Key] = Find.TickManager.TicksAbs + new IntRange(GenDate.TicksPerHour * 2, GenDate.TicksPerHour * 3).RandomInRange;
                            }
                        }
                    }
                }
            }

            if (voidPrisonerReleaseDeadlineTicks > 0)
            {
                if (Find.TickManager.TicksGame >= voidPrisonerReleaseDeadlineTicks)
                {
                    var map = Find.Maps.FirstOrDefault(y => y.mapPawns.PrisonersOfColony.Any(p => p.Faction == voidFaction));
                    if (map != null)
                    {
                        if (voidPrisonerReleaseRaidIndex == VoidDefOf.VoidPrisonerReleaseDemand.raids.Count())
                        {
                            voidPrisonerReleaseDeadlineTicks = -1;
                            voidPrisonerReleaseRaidIndex = -1;
                        }
                        else
                        {
                            VoidDefOf.VoidPrisonerReleaseDemand.raids[voidPrisonerReleaseRaidIndex].GenerateThreat(map);
                            voidPrisonerReleaseRaidIndex++;
                            voidPrisonerReleaseDeadlineTicks += VoidDefOf.VoidPrisonerReleaseDemand.raidIntervalTicks;
                        }
                    }
                    else
                    {
                        Find.LetterStack.ReceiveLetter(VoidDefOf.VoidPrisonerReleaseDemand.thankYouMessageTitle,
                            VoidDefOf.VoidPrisonerReleaseDemand.thankYouMessageText, LetterDefOf.PositiveEvent);
                        voidPrisonerReleaseDeadlineTicks = -1;
                        voidPrisonerReleaseRaidIndex = -1;
                    }
                }
            }
            else if ((lastVoidPrisonerReleaseDemandsTicks <= 0 || Find.TickManager.TicksGame - lastVoidPrisonerReleaseDemandsTicks
                >= VoidDefOf.VoidPrisonerReleaseDemand.prisonerReleaseDemandCooldownTicks) && Find.TickManager.TicksGame % 2500 == 0)
            {
                foreach (var playerMap in Find.Maps.Where(x => x.IsPlayerHome))
                {
                    var prisoners = playerMap.mapPawns.SlavesAndPrisonersOfColonySpawned.Where(x => x.Faction == voidFaction).ToList();
                    if (prisoners.Any())
                    {
                        Find.LetterStack.ReceiveLetter(VoidDefOf.VoidPrisonerReleaseDemand.voidStartingTitle,
                            VoidDefOf.VoidPrisonerReleaseDemand.voidStartingText, LetterDefOf.NegativeEvent, prisoners);
                        voidPrisonerReleaseDeadlineTicks = Find.TickManager.TicksGame + VoidDefOf.VoidPrisonerReleaseDemand.raidsAfterTicks;
                        voidPrisonerReleaseRaidIndex = 0;
                        lastVoidPrisonerReleaseDemandsTicks = Find.TickManager.TicksGame;
                    }
                }
            }

            if (localMap != null && VoidSettings.EnableSpawnOfNewVoidBasesNearby && VoidSettings.EnableVoidExpansion)
            {
                int day = GenDate.DayOfYear(Find.TickManager.TicksAbs, Find.WorldGrid.LongLatOf(localMap.Tile).x);
                if (prevDay != day && day % 28 == 0)
                {
                    IEnumerable<Settlement> voidSettlements = Find.WorldObjects.SettlementBases.Where(x => x.Faction == voidFaction);
                    newVoidBases.RemoveAll(x => x is null || x.Destroyed);
                    if (voidSettlements.Any() && newVoidBases.Count < VoidSettings.MaxAmountOfNewVoidBasesNearby && TryFindNewSettlementTile(out int tile, 5, 7))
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

            if (VoidSettings.EnableVoidContact && Find.TickManager.TicksGame % GenDate.TicksPerHour == 0)
            {
                var parms = StorytellerUtility.DefaultParmsNow(VoidDefOf2.Void_Contact.category, localMap);
                parms.faction = voidFaction;
                parms.target = localMap;
                if (IncidentWorker_VoidContact.ShouldExecute(parms))
                {
                    VoidDefOf2.Void_Contact.Worker.TryExecute(parms);
                }
            }

            if (neutralUntilTicks != -1 && Find.TickManager.TicksGame >= neutralUntilTicks)
            {
                if (IsEnlistedToVoid() is false)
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

            if (defencePactProtocolTicks != -1 && Find.TickManager.TicksGame >= defencePactProtocolTicks)
            {
                foreach (var faction in Find.FactionManager.AllFactions)
                {
                    if (faction.def.naturalEnemy || faction.def.permanentEnemy)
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

            if (frenemyProtocolTicks != -1 && Find.TickManager.TicksGame >= frenemyProtocolTicks)
            {
                var factions = Find.FactionManager.AllFactions.Where(x => x != voidFaction).ToList();
                foreach (var faction in factions)
                {
                    if (faction.def.permanentEnemy)
                    {
                        continue;
                    }

                    foreach (var otherFaction in factions.Where(x => x != faction))
                    {
                        if (otherFaction.GoodwillWith(faction) < 50)
                        {
                            faction.ChangeRelation(50, faction);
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
            foreach (var site in Find.WorldObjects.AllWorldObjects.Where(x => x.def == VoidDefOf.Void_PlanetaryKillerSite))
            {
                if (IncidentWorker_ActivateVoidPlanetaryKiller.IsValid(site.Tile) is false)
                {
                    site.Tile = IncidentWorker_ActivateVoidPlanetaryKiller.FindTileAtIceSheet();
                }
            }
        }
        public void SetVoidAsPermanentEnemy()
        {
            Faction voidFaction = Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID);
            voidFaction.ChangeRelation(-80);
            isPermanentEnemy = VoidDefOf.RH_VOID.permanentEnemy = true;
        }

        public static bool TryFindNewSettlementTile(out int tile, int minDist = 7, int maxDist = 27, bool allowCaravans = false, TileFinderMode tileFinderMode = TileFinderMode.Near, int nearThisTile = -1, bool exitOnFirstTileFound = false)
        {
            int findTile(int root)
            {
                return TileFinder.TryFindPassableTileWithTraversalDistance(root, minDist, maxDist, out int result, (int x) =>
                    !Find.WorldObjects.AnyWorldObjectAt(x) && TileFinder.IsValidTileForNewSettlement(x)
                    && VoidSettlementNearby(Find.AnyPlayerHomeMap.Tile), ignoreFirstTilePassability: false, tileFinderMode, canTraverseImpassable: false, exitOnFirstTileFound)
                    ? result
                    : TileFinder.TryFindPassableTileWithTraversalDistance(root, minDist, maxDist, out result, (int x) =>
                !Find.WorldObjects.AnyWorldObjectAt(x) && TileFinder.IsValidTileForNewSettlement(x), ignoreFirstTilePassability: false, tileFinderMode, canTraverseImpassable: true, exitOnFirstTileFound) ? result : (-1);
            }
            int tile2;
            if (nearThisTile != -1)
            {
                tile2 = nearThisTile;
            }
            else if (!TileFinder.TryFindRandomPlayerTile(out tile2, allowCaravans, (int x) => findTile(x) != -1))
            {
                tile = -1;
                return false;
            }
            tile = findTile(tile2);
            return tile != -1;
        }

        public static bool VoidSettlementNearby(int tile)
        {
            List<Settlement> voidSettlements = Find.WorldObjects.Settlements
                .Where(x => x.Faction == Find.FactionManager.FirstFactionOfDef(VoidDefOf.RH_VOID)).ToList();
            return voidSettlements.Any(x => Find.WorldGrid.ApproxDistanceInTiles(x.Tile, tile) <= 5f);
        }
        public void ConvertSettlement(Settlement settlementToConvert, Faction voidFaction)
        {
            Faction defeatedFaction = settlementToConvert.Faction;
            Settlement settlement = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
            settlement.SetFaction(voidFaction);
            settlement.Tile = settlementToConvert.Tile;
            settlement.Name = settlementToConvert.Name;
            Find.WorldObjects.Add(settlement);
            Find.LetterStack.ReceiveLetter("Void.SettlementIsDefeated".Translate(), "Void.SettlementIsDefeatedDesc".Translate(settlementToConvert.Name, settlementToConvert.Faction.Named("FACTION"))
                , VoidDefOf.Void_ThreatBig, settlement);
            settlementToConvert.Destroy();
            if (!Find.WorldObjects.SettlementBases.Where(x => x.Faction == defeatedFaction).Any())
            {
                defeatedFaction.defeated = true;
            }
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tickToNextBaseConversion, "tickToNextBaseConversion");
            Scribe_Collections.Look<Map, int>(ref voidReinforcementsToSend, "voidReinforcementsToSend", LookMode.Reference, LookMode.Value, ref workMaps, ref workInts);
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

        private List<Map> workMaps;
        private List<int> workInts;
    }
}