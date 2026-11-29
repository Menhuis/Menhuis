using System;
using System.Collections.Generic;
using IsekaiLeveling;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace GuildFactionAddon
{
    /// <summary>
    /// QuestPart for Guild Recruitment Duels.
    ///
    /// Lifecycle:
    ///   1. Quest accepted by player (InitiateSignal) → spawn the adventurer
    ///      hostile on the home map, register with GuildDuelGameComponent.
    ///   2. GameComponent monitors the duelist's HP each second.
    ///   3. HP ≤ 40% → OnDuelistSurrendered: pacify, transfer to player faction,
    ///      end quest with Success.
    ///   4. Duelist killed → OnDuelistDied: end quest with Fail, small goodwill loss.
    ///   5. Duelist despawned without dying → OnDuelistFled: end quest with Fail.
    /// </summary>
    public class QuestPart_GuildRecruitmentDuel : QuestPart
    {
        public PawnKindDef duelistKind;
        public string rankSuffix; // "F".."SSS" for IsekaiLeveling rank trait
        public Map targetMap;
        public string inSignalEnable;

        // Goodwill consequences (configurable per-quest at creation time).
        public int goodwillOnFail = -8;
        public int goodwillOnFlee = -3;
        public int goodwillOnSuccess = 5;

        private Pawn duelist;
        private bool accepted;
        private bool resolved;

        public Pawn Duelist => duelist;

        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                if (duelist != null && !duelist.Dead && duelist.Spawned)
                    yield return duelist;
            }
        }

        public override string DescriptionPart
        {
            get
            {
                if (!accepted)
                    return "GuildFaction_RecruitmentDuel_DescPart_Pending"
                        .Translate(rankSuffix ?? "?");
                if (resolved)
                    return "GuildFaction_RecruitmentDuel_DescPart_Resolved".Translate();
                if (duelist == null || duelist.Dead)
                    return "GuildFaction_RecruitmentDuel_DescPart_Lost".Translate();
                return "GuildFaction_RecruitmentDuel_DescPart_Active"
                    .Translate(duelist.LabelShortCap, rankSuffix ?? "?");
            }
        }

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (resolved) return;
            if (accepted) return;
            if (quest == null || quest.State != QuestState.Ongoing) return;

            // Mirrors QuestPart_IsekaiLocalHunt's robust accept-detection: any
            // signal received while Ongoing means the player accepted, except
            // explicit expiry signals which we must ignore.
            string tag = signal.tag;
            if (tag != null && tag.Contains("Expired")) return;

            accepted = true;
            try
            {
                SpawnAndStartDuel();
            }
            catch (Exception ex)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} Failed to spawn recruitment duelist: {ex}");

                // Don't blame the map for a version mismatch. The old catch-all
                // told players the duelist "could not reach your colony", which
                // is what sent people investigating colony placement and world
                // coverage when the real cause was a stale add-on build.
                bool mismatch = GuildCompatCheck.IsVersionMismatch(ex);
                ResolveFail(failKey: mismatch
                                ? "GuildFaction_VersionMismatch_Title"
                                : "GuildFaction_RecruitmentDuel_SpawnFailed_Title",
                            failDesc: mismatch
                                ? "GuildFaction_VersionMismatch_Desc"
                                : "GuildFaction_RecruitmentDuel_SpawnFailed_Desc",
                            applyGoodwill: 0);
            }
        }

        private void SpawnAndStartDuel()
        {
            Map map = ResolveMap();
            if (map == null)
            {
                ResolveFail(failKey: "GuildFaction_RecruitmentDuel_NoMap_Title",
                            failDesc: "GuildFaction_RecruitmentDuel_NoMap_Desc",
                            applyGoodwill: 0);
                return;
            }

            var duelistFaction = Find.FactionManager?.FirstFactionOfDef(
                DefDatabase<FactionDef>.GetNamedSilentFail("GuildFaction_DuelistTemp"));
            if (duelistFaction == null)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} GuildFaction_DuelistTemp faction missing — cannot spawn duelist.");
                ResolveFail(failKey: "GuildFaction_RecruitmentDuel_SpawnFailed_Title",
                            failDesc: "GuildFaction_RecruitmentDuel_SpawnFailed_Desc",
                            applyGoodwill: 0);
                return;
            }

            if (duelistKind == null)
            {
                ResolveFail(failKey: "GuildFaction_RecruitmentDuel_SpawnFailed_Title",
                            failDesc: "GuildFaction_RecruitmentDuel_SpawnFailed_Desc",
                            applyGoodwill: 0);
                return;
            }

            var req = new PawnGenerationRequest(
                kind: duelistKind,
                faction: duelistFaction,
                context: PawnGenerationContext.NonPlayer,
                tile: map.Tile,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: false,
                canGeneratePawnRelations: false,
                mustBeCapableOfViolence: true,
                colonistRelationChanceFactor: 0f,
                allowAddictions: false,
                biocodeWeaponChance: 0f,
                biocodeApparelChance: 0f);

            duelist = PawnGenerator.GeneratePawn(req);
            if (duelist == null)
            {
                ResolveFail(failKey: "GuildFaction_RecruitmentDuel_SpawnFailed_Title",
                            failDesc: "GuildFaction_RecruitmentDuel_SpawnFailed_Desc",
                            applyGoodwill: 0);
                return;
            }

            // Apply the advertised rank, then PIN it. The pin matters because
            // IsekaiLeveling postfixes LordMaker.MakeNewLord and re-ranks every
            // pawn in the new Lord relative to the colony's strongest member —
            // which would silently replace the rank this quest promised. The pin
            // lets PawnStatGenerator_AssignRankTrait_Guard undo that.
            if (!string.IsNullOrEmpty(rankSuffix))
            {
                GuildPinnedRankRegistry.Get()?.Pin(duelist, rankSuffix);

                if (GuildRankExtensions.TryParseRankSuffix(rankSuffix, out var duelistRank))
                {
                    // ReassertRank assigns the trait and distributes stats using
                    // the addon's own level bands, so level/stats/rank agree.
                    GuildRosterGenerator.ReassertRank(duelist, duelistRank);
                }
                else
                {
                    try { PawnStatGenerator.AssignRankTrait(duelist, rankSuffix); }
                    catch (Exception ex) { Log.Warning($"{GuildFactionMod.LogPrefix} AssignRankTrait failed for duelist: {ex.Message}"); }
                }
            }

            // Pick map edge spawn point.
            IntVec3 spawnLoc;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out spawnLoc, map, CellFinder.EdgeRoadChance_Friendly))
            {
                if (!CellFinder.TryFindRandomEdgeCellWith(
                        c => c.Standable(map) && !c.Fogged(map),
                        map, CellFinder.EdgeRoadChance_Ignore, out spawnLoc))
                {
                    spawnLoc = map.Center;
                }
            }

            // Full health, ready to fight.
            duelist.health.Reset();

            if (!GuildSpawn.TrySpawn(duelist, spawnLoc, map, Rot4.Random))
            {
                duelist = null;
                ResolveFail(failKey: "GuildFaction_RecruitmentDuel_SpawnFailed_Title",
                            failDesc: "GuildFaction_RecruitmentDuel_SpawnFailed_Desc",
                            applyGoodwill: 0);
                return;
            }

            // Send him at the colony as a one-pawn assault.
            try
            {
                LordMaker.MakeNewLord(
                    duelistFaction,
                    new LordJob_AssaultColony(duelistFaction, canKidnap: false, canTimeoutOrFlee: false),
                    map,
                    new List<Pawn> { duelist });
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Failed to assign assault Lord to duelist: {ex.Message}");
            }

            // Belt and braces: creating the Lord above is exactly when
            // IsekaiLeveling's raid re-ranker runs. The pinned-rank guard should
            // already have corrected it mid-flight, but reassert here so the
            // pawn the player meets always matches the quest description.
            if (!string.IsNullOrEmpty(rankSuffix)
                && GuildRankExtensions.TryParseRankSuffix(rankSuffix, out var pinnedRank))
            {
                GuildRosterGenerator.ReassertRank(duelist, pinnedRank);
            }

            // Register with the GameComponent so HP is monitored.
            var dgc = GuildDuelGameComponent.Get();
            dgc?.Register(new GuildDuelTracking(duelist, this));

            CameraJumper.TryJumpAndSelect(duelist);

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_RecruitmentDuel_Started_Title".Translate(),
                "GuildFaction_RecruitmentDuel_Started_Desc"
                    .Translate(duelist.LabelShortCap, rankSuffix ?? "?",
                               Mathf.RoundToInt(GuildDuelGameComponent.SurrenderHealthFraction * 100f).ToString()),
                LetterDefOf.ThreatBig,
                lookTargets: new LookTargets(duelist),
                relatedFaction: null,
                quest: quest);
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

        public override void Notify_PawnKilled(Pawn pawn, DamageInfo? dinfo)
        {
            if (resolved) return;
            if (pawn == null || pawn != duelist) return;

            // Killed by someone else's hand (visitors, traders, an ally's war party,
            // a wild or manhunting animal): the candidate is lost, but the Guild has
            // no quarrel with the colony over it. Only a kill with a known instigator
            // that is not the colony's counts; the colony's own pawns, animals,
            // turrets and traps, and deaths with no instigator at all, keep the
            // original penalty.
            Thing killer = dinfo?.Instigator;
            if (killer != null && killer != pawn
                && killer.Faction != Faction.OfPlayer
                && (killer.Faction == null || killer.Faction != pawn.Faction))
            {
                // A faction by its name; a factionless killer by its own label, with an
                // article unless it is a named pawn ("a cougar", not "cougar").
                string killerLabel = killer.Faction?.Name
                    ?? (killer is Pawn named && named.Name != null
                        ? killer.LabelShort
                        : Find.ActiveLanguageWorker.WithIndefiniteArticle(killer.LabelShort));
                OnDuelistKilledByOthers(killerLabel);
                return;
            }

            // Quest can fail via PawnKilled before tick noticed it.
            OnDuelistDied();
        }

        private void OnDuelistKilledByOthers(string killerLabel)
        {
            if (resolved) return;
            resolved = true;

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_RecruitmentDuel_KilledByOthers_Title".Translate(),
                "GuildFaction_RecruitmentDuel_KilledByOthers_Desc"
                    .Translate(duelist?.LabelShortCap ?? "the adventurer", killerLabel),
                LetterDefOf.NeutralEvent,
                lookTargets: GlobalTargetInfo.Invalid,
                relatedFaction: null,
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        // ── Resolution paths ──────────────────────────────────────────

        public void OnDuelistSurrendered()
        {
            if (resolved) return;
            if (duelist == null || duelist.Dead) { OnDuelistDied(); return; }

            resolved = true;

            try
            {
                // Stop combat behaviour.
                duelist.jobs?.StopAll();
                duelist.mindState?.mentalStateHandler?.Reset();

                // Detach from the assault Lord so AI does not keep fighting.
                // Use the canonical Notify_PawnLost so the Lord cleans up correctly.
                duelist.GetLord()?.Notify_PawnLost(duelist, PawnLostCondition.ChangedFaction);

                // Tend any bleeding so they do not die immediately after joining.
                StabilizeBleeding(duelist);

                // Transfer to player faction. SetFaction also clears hostility flags.
                duelist.SetFaction(Faction.OfPlayer);

                // Release the rank pin immediately on joining. From here the
                // duelist is a colonist and owns their own progression; leaving
                // the pin in place would let the rank guard reset their level
                // and stats every time they crossed a rank threshold.
                GuildPinnedRankRegistry.Get()?.Unpin(duelist);

                // Cancel any colonist / ally jobs that were targeting the duelist
                // so they stop attacking now that they're allied.
                StopAttackersTargeting(duelist);

                // Friendly goodwill bump with the real Guild faction.
                ApplyGuildGoodwill(goodwillOnSuccess, success: true);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} OnDuelistSurrendered cleanup failed: {ex.Message}");
            }

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_RecruitmentDuel_Won_Title".Translate(),
                "GuildFaction_RecruitmentDuel_Won_Desc"
                    .Translate(duelist?.LabelShortCap ?? "the adventurer", rankSuffix ?? "?"),
                LetterDefOf.PositiveEvent,
                lookTargets: duelist != null ? new LookTargets(duelist) : (LookTargets)GlobalTargetInfo.Invalid,
                relatedFaction: null,
                quest: quest);

            EndQuest(QuestEndOutcome.Success);
        }

        public void OnDuelistDied()
        {
            if (resolved) return;
            resolved = true;

            ApplyGuildGoodwill(goodwillOnFail, success: false);

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_RecruitmentDuel_Killed_Title".Translate(),
                "GuildFaction_RecruitmentDuel_Killed_Desc"
                    .Translate(duelist?.LabelShortCap ?? "the adventurer",
                               Mathf.Abs(goodwillOnFail).ToString()),
                LetterDefOf.NegativeEvent,
                lookTargets: GlobalTargetInfo.Invalid,
                relatedFaction: null,
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        public void OnDuelistFled()
        {
            if (resolved) return;
            resolved = true;

            ApplyGuildGoodwill(goodwillOnFlee, success: false);

            Find.LetterStack?.ReceiveLetter(
                "GuildFaction_RecruitmentDuel_Fled_Title".Translate(),
                "GuildFaction_RecruitmentDuel_Fled_Desc"
                    .Translate(duelist?.LabelShortCap ?? "the adventurer"),
                LetterDefOf.NeutralEvent,
                lookTargets: GlobalTargetInfo.Invalid,
                relatedFaction: null,
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        private void ResolveFail(string failKey, string failDesc, int applyGoodwill)
        {
            if (resolved) return;
            resolved = true;

            if (applyGoodwill != 0) ApplyGuildGoodwill(applyGoodwill, success: false);

            Find.LetterStack?.ReceiveLetter(
                failKey.Translate(),
                failDesc.Translate(),
                LetterDefOf.NegativeEvent,
                lookTargets: GlobalTargetInfo.Invalid,
                relatedFaction: null,
                quest: quest);

            EndQuest(QuestEndOutcome.Fail);
        }

        /// <summary>
        /// Called by RimWorld whenever the quest ends, including the expiry path
        /// that our signal handler deliberately ignores. Without this the rank
        /// pin outlived the quest: a challenger left alive when the completion
        /// deadline passed stayed pinned forever, so once the player arrested
        /// and recruited them, every later rank-threshold crossing dragged the
        /// colonist back into the old duel band and re-rolled level and stats.
        /// </summary>
        public override void Cleanup()
        {
            base.Cleanup();
            GuildPinnedRankRegistry.Get()?.Unpin(duelist);
            GuildDuelGameComponent.Get()?.Unregister(FindMyTracking());
        }

        private void EndQuest(QuestEndOutcome outcome)
        {
            // Unregister from tracker if still present.
            GuildDuelGameComponent.Get()?.Unregister(FindMyTracking());

            // Release the rank pin. The duel is over, so a recruited duelist is
            // now a normal colonist who should be free to level and rank up.
            GuildPinnedRankRegistry.Get()?.Unpin(duelist);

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
                    Log.Warning($"{GuildFactionMod.LogPrefix} Quest.End had a minor issue: {ex.Message}");
                }
            });
        }

        private GuildDuelTracking FindMyTracking()
        {
            // Lightweight: GameComponent will scrub null/invalid records on next tick.
            return null;
        }

        private static void ApplyGuildGoodwill(int delta, bool success)
        {
            if (delta == 0) return;
            try
            {
                var guild = Find.FactionManager?.FirstFactionOfDef(
                    DefDatabase<FactionDef>.GetNamedSilentFail(
                        GuildRosterWorldComponent.GuildFactionDefName));
                if (guild == null) return;
                if (guild.HostileTo(Faction.OfPlayer) && delta > 0) return;

                guild.TryAffectGoodwillWith(
                    Faction.OfPlayer, delta,
                    canSendMessage: true,
                    canSendHostilityLetter: !success);
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} Goodwill change failed: {ex.Message}");
            }
        }

        private static void StopAttackersTargeting(Pawn newAlly)
        {
            if (newAlly?.Map == null) return;
            try
            {
                var map = newAlly.Map;
                var pawns = map.mapPawns?.AllPawnsSpawned;
                if (pawns == null) return;

                for (int i = 0; i < pawns.Count; i++)
                {
                    var p = pawns[i];
                    if (p == null || p == newAlly || p.Dead || p.Destroyed) continue;
                    // Only stop pawns that are now allied with the ex-duelist.
                    if (p.Faction == null || p.HostileTo(newAlly)) continue;

                    // Forget the ex-duelist as a perceived threat.
                    if (p.mindState != null) p.mindState.enemyTarget = null;
                    var jobTracker = p.jobs;
                    if (jobTracker == null) continue;

                    var curJob = jobTracker.curJob;
                    if (curJob != null && JobTargetsPawn(curJob, newAlly))
                    {
                        jobTracker.EndCurrentJob(JobCondition.InterruptForced);
                    }

                    // Drop any queued jobs aimed at the new ally too.
                    if (jobTracker.jobQueue != null)
                    {
                        for (int q = jobTracker.jobQueue.Count - 1; q >= 0; q--)
                        {
                            var qj = jobTracker.jobQueue[q]?.job;
                            if (qj != null && JobTargetsPawn(qj, newAlly))
                            {
                                jobTracker.jobQueue.Extract(qj);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} StopAttackersTargeting failed: {ex.Message}");
            }
        }

        private static bool JobTargetsPawn(Job job, Pawn target)
        {
            if (job == null || target == null) return false;
            if (job.targetA.Thing == target) return true;
            if (job.targetB.Thing == target) return true;
            if (job.targetC.Thing == target) return true;
            if (job.targetQueueA != null)
            {
                for (int i = 0; i < job.targetQueueA.Count; i++)
                    if (job.targetQueueA[i].Thing == target) return true;
            }
            if (job.targetQueueB != null)
            {
                for (int i = 0; i < job.targetQueueB.Count; i++)
                    if (job.targetQueueB[i].Thing == target) return true;
            }
            return false;
        }

        private static void StabilizeBleeding(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null) return;
            try
            {
                // Tend a few of the worst bleeding injuries to prevent immediate death.
                var all = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!(all[i] is Hediff_Injury h)) continue;
                    if (h.IsTended()) continue;
                    if (!h.def.tendable) continue;
                    h.Tended(0.7f, 0.7f);
                }
            }
            catch { /* best effort */ }
        }

        // NOTE: the local level-band table that used to live here was removed.
        // It duplicated GuildRankExtensions.GetLevelBand() and had already
        // drifted out of sync (it still capped SSS at 600 after the real band
        // was widened to 800). Rank/level/stat handling now goes through
        // GuildRosterGenerator.ReassertRank so there is a single source of truth.

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref duelistKind, "duelistKind");
            Scribe_Values.Look(ref rankSuffix, "rankSuffix", "F");
            Scribe_References.Look(ref targetMap, "targetMap");
            Scribe_References.Look(ref duelist, "duelist");
            Scribe_Values.Look(ref accepted, "accepted", false);
            Scribe_Values.Look(ref resolved, "resolved", false);
            Scribe_Values.Look(ref inSignalEnable, "inSignalEnable");
            Scribe_Values.Look(ref goodwillOnFail, "goodwillOnFail", -8);
            Scribe_Values.Look(ref goodwillOnFlee, "goodwillOnFlee", -3);
            Scribe_Values.Look(ref goodwillOnSuccess, "goodwillOnSuccess", 5);
        }
    }
}
