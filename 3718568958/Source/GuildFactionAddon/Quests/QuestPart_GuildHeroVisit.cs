using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace GuildFactionAddon
{
    /// <summary>
    /// QuestPart for the Hero's Party Visit.
    ///
    /// Lifecycle:
    ///   1. Player accepts the offer (any non-expiry signal while Ongoing) →
    ///      pull Hero + Guild Master + 2 S-rank companions from the Guild
    ///      roster, drop them onto the player's home map as guests under a
    ///      LordJob_VisitColony. Record arrivalTick.
    ///   2. Per-tick (throttled) we monitor:
    ///        - Hero death → catastrophic fail (-100 goodwill, faction hostile,
    ///          remaining party turn into an assault).
    ///        - Hero downed → fail (-25 goodwill).
    ///        - Hero mood &lt; 35% accumulated past 7,500 ticks → fail (-10).
    ///        - 3 in-game days elapsed alive → success (+25, silver + a
    ///          masterwork plasteel longsword).
    ///   3. On any non-catastrophic resolution we replace the visit Lord with
    ///      LordJob_ExitMapBest so the party walks off the map naturally.
    /// </summary>
    public class QuestPart_GuildHeroVisit : QuestPart
    {
        public Map targetMap;
        public string inSignalEnable;

        // Visiting party (resolved on accept).
        private Pawn hero;
        private Pawn guildMaster;
        private List<Pawn> companions = new List<Pawn>();
        private Lord visitLord;

        private bool accepted;
        private bool resolved;
        private int arrivalTick;
        private int lowMoodTicks;

        // Tunable consequences.
        public const int MoodSuccessGoodwill = 25;
        public const int MoodFailGoodwill = -10;
        public const int AttackedFailGoodwill = -25;
        public const int KillFailGoodwill = -100;

        public const float MoodFailThreshold = 0.35f;
        public const int MoodFailLimitTicks = 7500;
        public const int VisitDurationTicks = 180000; // 3 in-game days at 60000/day
        public const int TickInterval = 250;
        // Extra ticks granted to the visit Lord beyond our own duration, so the
        // Lord never expires first and starts walking the party off the map.
        public const int LordDurationBuffer = 5000;

        private IEnumerable<Pawn> AllVisitors
        {
            get
            {
                if (hero != null) yield return hero;
                if (guildMaster != null) yield return guildMaster;
                if (companions != null)
                {
                    for (int i = 0; i < companions.Count; i++)
                        if (companions[i] != null) yield return companions[i];
                }
            }
        }

        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                foreach (var p in AllVisitors)
                    if (p != null && !p.Dead && p.Spawned)
                        yield return p;
            }
        }

        public override string DescriptionPart
        {
            get
            {
                if (!accepted) return "GuildFaction_HeroVisit_DescPart_Pending".Translate();
                if (resolved) return "GuildFaction_HeroVisit_DescPart_Resolved".Translate();
                int remaining = arrivalTick + VisitDurationTicks - Find.TickManager.TicksGame;
                if (remaining < 0) remaining = 0;
                return "GuildFaction_HeroVisit_DescPart_Active"
                    .Translate(hero?.LabelShortCap ?? "the Hero",
                               remaining.ToStringTicksToPeriod(allowSeconds: false));
            }
        }

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (resolved) return;
            if (accepted) return;
            if (quest == null || quest.State != QuestState.Ongoing) return;

            string tag = signal.tag;
            if (tag != null && tag.Contains("Expired")) return;

            accepted = true;
            try
            {
                SpawnAndStartVisit();
            }
            catch (Exception ex)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} Hero visit spawn failed: {ex}");
                ResolveFail("GuildFaction_HeroVisit_SpawnFailed_Title",
                            "GuildFaction_HeroVisit_SpawnFailed_Desc", 0);
            }
        }

        private void SpawnAndStartVisit()
        {
            Map map = ResolveMap();
            if (map == null)
            {
                ResolveFail("GuildFaction_HeroVisit_NoMap_Title",
                            "GuildFaction_HeroVisit_NoMap_Desc", 0);
                return;
            }

            var registry = GuildRosterWorldComponent.Get();
            if (registry == null)
            {
                ResolveFail("GuildFaction_HeroVisit_SpawnFailed_Title",
                            "GuildFaction_HeroVisit_SpawnFailed_Desc", 0);
                return;
            }

            var leoRec = registry.GetLeo();
            var gmRec = registry.GetGuildMaster();
            if (leoRec == null || !leoRec.isAlive || leoRec.pawn == null || leoRec.pawn.Dead ||
                gmRec  == null || !gmRec.isAlive  || gmRec.pawn  == null || gmRec.pawn.Dead)
            {
                ResolveFail("GuildFaction_HeroVisit_SpawnFailed_Title",
                            "GuildFaction_HeroVisit_SpawnFailed_Desc", 0);
                return;
            }

            hero = leoRec.pawn;
            guildMaster = gmRec.pawn;

            // Verify hero/GM aren't already on a map (could be in another quest).
            if (hero.Spawned || guildMaster.Spawned)
            {
                ResolveFail("GuildFaction_HeroVisit_SpawnFailed_Title",
                            "GuildFaction_HeroVisit_SpawnFailed_Desc", 0);
                return;
            }

            // Pick 2 alive S-rank companions in slot order.
            companions.Clear();
            foreach (var rec in registry.GetByRank(GuildRank.S))
            {
                if (rec == null || !rec.isAlive) continue;
                var p = rec.pawn;
                if (p == null || p.Dead || p.Spawned) continue;
                if (p == hero || p == guildMaster) continue;
                companions.Add(p);
                if (companions.Count >= 2) break;
            }
            if (companions.Count < 2)
            {
                ResolveFail("GuildFaction_HeroVisit_SpawnFailed_Title",
                            "GuildFaction_HeroVisit_SpawnFailed_Desc", 0);
                return;
            }

            // Pick map edge spawn cell.
            IntVec3 spawnRoot;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out spawnRoot, map, CellFinder.EdgeRoadChance_Friendly))
            {
                if (!CellFinder.TryFindRandomEdgeCellWith(
                        c => c.Standable(map) && !c.Fogged(map),
                        map, CellFinder.EdgeRoadChance_Ignore, out spawnRoot))
                {
                    spawnRoot = map.Center;
                }
            }

            var spawned = new List<Pawn>();
            foreach (var pawn in AllVisitors)
            {
                if (pawn == null) continue;
                if (Find.WorldPawns.Contains(pawn))
                {
                    try { Find.WorldPawns.RemovePawn(pawn); }
                    catch (Exception ex) { Log.Warning($"{GuildFactionMod.LogPrefix} RemovePawn: {ex.Message}"); }
                }

                IntVec3 cell = CellFinder.RandomClosewalkCellNear(spawnRoot, map, 4);
                try
                {
                    // keep: a visitor is a roster member, sent back to the world if another
                    // mod's code breaks them as they are placed (see GuildSpawn).
                    if (!GuildSpawn.TrySpawn(pawn, cell, map, Rot4.Random, keep: true))
                        continue;
                    pawn.guest?.SetGuestStatus(Faction.OfPlayer, GuestStatus.Guest);
                    spawned.Add(pawn);
                }
                catch (Exception ex)
                {
                    Log.Warning($"{GuildFactionMod.LogPrefix} Failed to spawn visitor {pawn.LabelShortCap}: {ex.Message}");
                }
            }

            if (spawned.Count == 0 || hero.Map == null)
            {
                ResolveFail("GuildFaction_HeroVisit_SpawnFailed_Title",
                            "GuildFaction_HeroVisit_SpawnFailed_Desc", 0);
                return;
            }

            // Group lord — visit colony as guests.
            try
            {
                var faction = spawned[0].Faction ?? GetGuildFaction();
                IntVec3 chill = CellFinder.RandomClosewalkCellNear(map.Center, map, 8);
                // Pass our stay length explicitly. Left to its default the
                // vanilla visitor lord departs after a few in-game hours, which
                // is what produced the "visitors are leaving" message partway
                // through what is supposed to be a three-day stay. The small
                // buffer keeps the lord alive past our own completion check so
                // the two timers can't race at the boundary.
                visitLord = LordMaker.MakeNewLord(
                    faction,
                    new LordJob_VisitColony(faction, chill, VisitDurationTicks + LordDurationBuffer),
                    map,
                    spawned);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Failed to assign visit Lord: {ex.Message}");
            }

            arrivalTick = Find.TickManager.TicksGame;
            lowMoodTicks = 0;

            GuildHeroVisitGameComponent.Get()?.Register(this);

            CameraJumper.TryJumpAndSelect(hero);

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_HeroVisit_Started_Title".Translate(),
                "GuildFaction_HeroVisit_Started_Desc".Translate(hero.LabelShortCap),
                LetterDefOf.PositiveEvent,
                lookTargets: new LookTargets(hero),
                relatedFaction: GetGuildFaction(),
                quest: quest);
        }

        /// <summary>Called by GuildHeroVisitGameComponent each tick while accepted.</summary>
        public void Tick()
        {
            if (resolved || !accepted) return;
            if (Find.TickManager.TicksGame % TickInterval != 0) return;

            if (hero == null || hero.Dead)
            {
                OnHeroKilled();
                return;
            }

            if (hero.Spawned && hero.Downed)
            {
                OnHeroAttacked();
                return;
            }

            // The party has to actually be here. Previously success was decided
            // purely on elapsed time, so if the group wandered off the map the
            // quest still completed and paid out in full.
            if (!hero.Spawned && hero.MapHeld == null)
            {
                OnPartyDepartedEarly();
                return;
            }

            // Safety net: if anything cuts the visit Lord short before our time
            // is up, put the party back under a fresh visiting Lord rather than
            // letting them drift off.
            MaintainVisitLord();

            float mood = hero.needs?.mood?.CurLevelPercentage ?? 1f;
            if (mood < MoodFailThreshold)
            {
                lowMoodTicks += TickInterval;
                if (lowMoodTicks >= MoodFailLimitTicks)
                {
                    OnHeroMoodFail();
                    return;
                }
            }

            if (Find.TickManager.TicksGame - arrivalTick >= VisitDurationTicks)
            {
                OnVisitConcluded();
                return;
            }
        }

        public override void Notify_PawnKilled(Pawn pawn, DamageInfo? dinfo)
        {
            if (resolved) return;
            if (pawn != null && pawn == hero) OnHeroKilled();
        }

        // ── Resolution paths ─────────────────────────────────────────

        private void OnVisitConcluded()
        {
            if (resolved) return;
            resolved = true;

            try
            {
                ApplyGuildGoodwill(MoodSuccessGoodwill);
                if (hero != null && hero.Spawned)
                    DropRewards(hero.Position, hero.Map);
                ReplaceVisitLordWithExit();
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} OnVisitConcluded cleanup: {ex.Message}");
            }

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_HeroVisit_Won_Title".Translate(),
                "GuildFaction_HeroVisit_Won_Desc".Translate(hero?.LabelShortCap ?? "the Hero"),
                LetterDefOf.PositiveEvent,
                lookTargets: hero != null && hero.Spawned ? new LookTargets(hero) : (LookTargets)GlobalTargetInfo.Invalid,
                relatedFaction: GetGuildFaction(),
                quest: quest);

            EndQuest(QuestEndOutcome.Success);
        }

        /// <summary>
        /// Re-issue the visiting Lord if it has gone missing or entered its exit
        /// toil while the stay still has time left on it.
        /// </summary>
        private void MaintainVisitLord()
        {
            try
            {
                if (Find.TickManager.TicksGame - arrivalTick >= VisitDurationTicks) return;

                bool leaving = visitLord == null
                            || visitLord.CurLordToil is LordToil_ExitMap
                            || !(visitLord.LordJob is LordJob_VisitColony);
                if (!leaving) return;

                var stillHere = new List<Pawn>();
                foreach (var p in AllVisitors)
                    if (p != null && !p.Dead && p.Spawned) stillHere.Add(p);
                if (stillHere.Count == 0) return;

                Map map = stillHere[0].Map;
                if (map == null) return;

                if (visitLord != null)
                {
                    try { map.lordManager.RemoveLord(visitLord); }
                    catch { /* lord already gone */ }
                }

                var faction = stillHere[0].Faction;
                int remaining = Mathf.Max(
                    TickInterval,
                    arrivalTick + VisitDurationTicks - Find.TickManager.TicksGame);
                IntVec3 chill = CellFinder.RandomClosewalkCellNear(map.Center, map, 8);
                visitLord = LordMaker.MakeNewLord(
                    faction,
                    new LordJob_VisitColony(faction, chill, remaining + LordDurationBuffer),
                    map,
                    stillHere);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} MaintainVisitLord failed: {ex.Message}");
            }
        }

        /// <summary>
        /// The party left the map before the stay was up. Not the player's doing,
        /// so no goodwill penalty — but no rewards either, since the visit never
        /// actually ran its course.
        /// </summary>
        private void OnPartyDepartedEarly()
        {
            if (resolved) return;
            resolved = true;

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_HeroVisit_LeftEarly_Title".Translate(),
                "GuildFaction_HeroVisit_LeftEarly_Desc".Translate(hero?.LabelShortCap ?? "the Hero"),
                LetterDefOf.NeutralEvent,
                lookTargets: GlobalTargetInfo.Invalid,
                relatedFaction: GetGuildFaction(),
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        private void OnHeroMoodFail()
        {
            if (resolved) return;
            resolved = true;

            ApplyGuildGoodwill(MoodFailGoodwill);
            ReplaceVisitLordWithExit();

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_HeroVisit_MoodFail_Title".Translate(),
                "GuildFaction_HeroVisit_MoodFail_Desc".Translate(hero?.LabelShortCap ?? "the Hero"),
                LetterDefOf.NegativeEvent,
                lookTargets: hero != null && hero.Spawned ? new LookTargets(hero) : (LookTargets)GlobalTargetInfo.Invalid,
                relatedFaction: GetGuildFaction(),
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        private void OnHeroAttacked()
        {
            if (resolved) return;
            resolved = true;

            ApplyGuildGoodwill(AttackedFailGoodwill);
            ReplaceVisitLordWithExit();

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_HeroVisit_Attacked_Title".Translate(),
                "GuildFaction_HeroVisit_Attacked_Desc".Translate(hero?.LabelShortCap ?? "the Hero"),
                LetterDefOf.NegativeEvent,
                lookTargets: hero != null && hero.Spawned ? new LookTargets(hero) : (LookTargets)GlobalTargetInfo.Invalid,
                relatedFaction: GetGuildFaction(),
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        private void OnHeroKilled()
        {
            if (resolved) return;
            resolved = true;

            try
            {
                var guild = GetGuildFaction();
                if (guild != null)
                {
                    guild.TryAffectGoodwillWith(Faction.OfPlayer, KillFailGoodwill,
                        canSendMessage: true, canSendHostilityLetter: true);
                    try
                    {
                        guild.SetRelationDirect(Faction.OfPlayer, FactionRelationKind.Hostile, false);
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"{GuildFactionMod.LogPrefix} SetRelationDirect failed: {ex.Message}");
                    }
                }

                ConvertRemainingVisitorsToRaid();
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} OnHeroKilled cleanup: {ex.Message}");
            }

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_HeroVisit_Killed_Title".Translate(),
                "GuildFaction_HeroVisit_Killed_Desc".Translate(hero?.LabelShortCap ?? "the Hero"),
                LetterDefOf.ThreatBig,
                lookTargets: hero != null ? new LookTargets(hero) : (LookTargets)GlobalTargetInfo.Invalid,
                relatedFaction: GetGuildFaction(),
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        private void ResolveFail(string titleKey, string descKey, int goodwill)
        {
            if (resolved) return;
            resolved = true;

            if (goodwill != 0) ApplyGuildGoodwill(goodwill);

            Find.LetterStack?.ReceiveLetter(
                titleKey.Translate(),
                descKey.Translate(),
                LetterDefOf.NegativeEvent,
                lookTargets: GlobalTargetInfo.Invalid,
                relatedFaction: null,
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        // ── Helpers ──────────────────────────────────────────────────

        private static Faction GetGuildFaction()
        {
            return Find.FactionManager?.FirstFactionOfDef(
                DefDatabase<FactionDef>.GetNamedSilentFail(
                    GuildRosterWorldComponent.GuildFactionDefName));
        }

        private static void ApplyGuildGoodwill(int delta)
        {
            if (delta == 0) return;
            try
            {
                var guild = GetGuildFaction();
                if (guild == null) return;
                if (guild.HostileTo(Faction.OfPlayer) && delta > 0) return;
                guild.TryAffectGoodwillWith(Faction.OfPlayer, delta,
                    canSendMessage: true, canSendHostilityLetter: delta < 0);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Goodwill: {ex.Message}");
            }
        }

        private void ReplaceVisitLordWithExit()
        {
            try
            {
                var spawnedNow = new List<Pawn>();
                foreach (var p in AllVisitors)
                    if (p != null && !p.Dead && p.Spawned) spawnedNow.Add(p);

                if (spawnedNow.Count == 0) return;
                Map map = spawnedNow[0].Map;
                if (map == null) return;

                if (visitLord != null)
                {
                    try { map.lordManager.RemoveLord(visitLord); }
                    catch (Exception ex) { Log.Warning($"{GuildFactionMod.LogPrefix} RemoveLord: {ex.Message}"); }
                }

                var faction = spawnedNow[0].Faction;
                visitLord = LordMaker.MakeNewLord(
                    faction,
                    new LordJob_ExitMapBest(LocomotionUrgency.Walk),
                    map,
                    spawnedNow);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} ReplaceVisitLordWithExit: {ex.Message}");
            }
        }

        private void ConvertRemainingVisitorsToRaid()
        {
            try
            {
                var stillAlive = new List<Pawn>();
                foreach (var p in AllVisitors)
                {
                    if (p == null || p == hero) continue;
                    if (p.Dead || !p.Spawned) continue;
                    stillAlive.Add(p);
                    try { p.guest?.SetGuestStatus(null); }
                    catch { /* best effort */ }
                }
                if (stillAlive.Count == 0) return;
                Map map = stillAlive[0].Map;
                if (map == null) return;

                if (visitLord != null)
                {
                    try { map.lordManager.RemoveLord(visitLord); }
                    catch { /* best effort */ }
                }

                var guild = GetGuildFaction() ?? stillAlive[0].Faction;
                visitLord = LordMaker.MakeNewLord(
                    guild,
                    new LordJob_AssaultColony(guild, canKidnap: false, canTimeoutOrFlee: false),
                    map,
                    stillAlive);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} ConvertRemainingVisitorsToRaid: {ex.Message}");
            }
        }

        private static void DropRewards(IntVec3 dropCell, Map dropMap)
        {
            if (dropMap == null || !dropCell.IsValid) return;
            try
            {
                var silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                silver.stackCount = 2000;
                GenPlace.TryPlaceThing(silver, dropCell, dropMap, ThingPlaceMode.Near);

                var swordDef = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Longsword");
                var plasteel = DefDatabase<ThingDef>.GetNamedSilentFail("Plasteel");
                if (swordDef != null && plasteel != null)
                {
                    var sword = ThingMaker.MakeThing(swordDef, plasteel);
                    sword.TryGetComp<CompQuality>()?.SetQuality(
                        QualityCategory.Masterwork, ArtGenerationContext.Outsider);
                    GenPlace.TryPlaceThing(sword, dropCell, dropMap, ThingPlaceMode.Near);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} DropRewards: {ex.Message}");
            }
        }

        private Map ResolveMap()
        {
            if (targetMap != null && !targetMap.Disposed && Find.Maps.Contains(targetMap)
                && targetMap.mapPawns?.FreeColonistsCount > 0)
                return targetMap;
            foreach (var m in Find.Maps)
            {
                if (m != null && !m.Disposed && m.IsPlayerHome
                    && m.mapPawns?.FreeColonistsCount > 0)
                    return m;
            }
            var fb = Find.AnyPlayerHomeMap;
            if (fb != null && !fb.Disposed) return fb;
            return null;
        }

        private void EndQuest(QuestEndOutcome outcome)
        {
            GuildHeroVisitGameComponent.Get()?.Unregister(this);

            var q = quest;
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                try
                {
                    if (q != null && q.State == QuestState.Ongoing)
                        q.End(outcome, sendLetter: false, playSound: false);
                }
                catch (Exception ex)
                {
                    Log.Warning($"{GuildFactionMod.LogPrefix} Quest.End minor issue: {ex.Message}");
                }
            });
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref targetMap, "targetMap");
            Scribe_References.Look(ref hero, "hero");
            Scribe_References.Look(ref guildMaster, "guildMaster");
            Scribe_Collections.Look(ref companions, "companions", LookMode.Reference);
            Scribe_References.Look(ref visitLord, "visitLord");
            Scribe_Values.Look(ref accepted, "accepted", false);
            Scribe_Values.Look(ref resolved, "resolved", false);
            Scribe_Values.Look(ref arrivalTick, "arrivalTick", 0);
            Scribe_Values.Look(ref lowMoodTicks, "lowMoodTicks", 0);
            Scribe_Values.Look(ref inSignalEnable, "inSignalEnable");

            if (Scribe.mode == LoadSaveMode.PostLoadInit && companions == null)
                companions = new List<Pawn>();
        }
    }
}
