using System;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Handles the case where the player adds the Guild Faction Add-on to a
    /// save that was created before the mod was installed. Vanilla only spawns
    /// factions during world generation, so a missing faction on a mid-save
    /// install will silently never appear unless we add it ourselves.
    ///
    /// On every Game.FinalizeInit we check whether the Guild faction exists in
    /// the world. If it doesn't, we queue a confirmation Dialog_MessageBox
    /// (the same UI vanilla uses for similar prompts). On accept we generate
    /// the faction, place a Guild Hall settlement on a temperate tile, then
    /// kick the existing roster generator to populate the 40 named members.
    /// </summary>
    public static class GuildFactionMidsaveSpawner
    {
        // Don't re-prompt within the same session if the player declined —
        // they can quit and reload to get the prompt again.
        private static bool _promptedThisSession;

        public static void ResetSessionFlag() => _promptedThisSession = false;

        /// <summary>
        /// Silently auto-creates the hidden GuildFaction_DuelistTemp faction
        /// if it's missing. This faction is required for Recruitment Duel
        /// quests but only spawns at world generation via requiredCountAtGameStart,
        /// so any mid-save install (or world where it got destroyed) leaves it
        /// absent. Without it, every duel quest fails on accept with
        /// "the pawn could not reach your colony".
        ///
        /// No prompt — the faction is hidden, has no settlement, and exists
        /// purely as an internal hostility container for spawned duelists.
        /// Cheap to call: it short-circuits when the faction is already present.
        /// </summary>
        public static void EnsureHiddenDuelistFaction()
        {
            try
            {
                var def = DefDatabase<FactionDef>.GetNamedSilentFail("GuildFaction_DuelistTemp");
                if (def == null) return;
                if (Find.FactionManager?.FirstFactionOfDef(def) != null) return;

                var faction = FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(def));
                Find.FactionManager.Add(faction);

                Log.Message($"{GuildFactionMod.LogPrefix} Auto-spawned missing GuildFaction_DuelistTemp (mid-save install).");
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} EnsureHiddenDuelistFaction failed: {ex.Message}");
            }
        }

        public static void CheckAndPrompt()
        {
            if (_promptedThisSession) return;

            try
            {
                var factionDef = DefDatabase<FactionDef>.GetNamedSilentFail(
                    GuildRosterWorldComponent.GuildFactionDefName);
                if (factionDef == null) return;

                var existing = Find.FactionManager?.FirstFactionOfDef(factionDef);
                if (existing != null) return; // Already in the world.

                _promptedThisSession = true;

                // Defer until after FinalizeInit completes so the WindowStack
                // is ready and the world is fully loaded.
                LongEventHandler.ExecuteWhenFinished(() =>
                {
                    try
                    {
                        Find.WindowStack.Add(new Dialog_MessageBox(
                            "GuildFaction_AddMissingFaction_Desc".Translate(),
                            buttonAText:  "GuildFaction_AddMissingFaction_Confirm".Translate(),
                            buttonAAction: () => SpawnFactionAndSettlement(factionDef),
                            buttonBText:  "GuildFaction_AddMissingFaction_Cancel".Translate(),
                            buttonBAction: null,
                            title:         "GuildFaction_AddMissingFaction_Title".Translate(),
                            buttonADestructive: false));
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"{GuildFactionMod.LogPrefix} Failed to open mid-save dialog: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                Log.Warning($"{GuildFactionMod.LogPrefix} CheckAndPrompt failed: {ex.Message}");
            }
        }

        private static void SpawnFactionAndSettlement(FactionDef factionDef)
        {
            try
            {
                // Re-check at click time: another mod, a previous click, or a
                // re-entered dialog could have already created the faction
                // between the prompt opening and the player confirming it.
                if (Find.FactionManager?.FirstFactionOfDef(factionDef) != null)
                {
                    Log.Message($"{GuildFactionMod.LogPrefix} Mid-save spawn skipped — faction already exists.");
                    return;
                }

                // Generate the faction itself.
                var faction = FactionGenerator.NewGeneratedFaction(
                    new FactionGeneratorParms(factionDef));
                Find.FactionManager.Add(faction);

                // Pick a tile and place the Guild Hall settlement.
                int tile = TileFinder.RandomSettlementTileFor(faction, mustBeAutoChoosable: false);
                if (tile < 0)
                {
                    Log.Warning($"{GuildFactionMod.LogPrefix} No valid tile found for Guild Hall.");
                    Messages.Message("GuildFaction_FactionAddFailed".Translate(),
                        MessageTypeDefOf.NegativeEvent, historical: false);
                    return;
                }

                // Don't double-up if the faction somehow already owns a settlement.
                bool alreadyHasSettlement = false;
                var settlements = Find.WorldObjects?.Settlements;
                if (settlements != null)
                {
                    for (int i = 0; i < settlements.Count; i++)
                        if (settlements[i]?.Faction == faction) { alreadyHasSettlement = true; break; }
                }

                if (!alreadyHasSettlement)
                {
                    var settlement = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
                    settlement.SetFaction(faction);
                    settlement.Tile = tile;
                    settlement.Name = "Guild Hall";
                    Find.WorldObjects.Add(settlement);
                }

                // Also create the hidden duelist faction immediately so
                // Recruitment Duels work without waiting for the next load.
                EnsureHiddenDuelistFaction();

                // Generate the canonical 40-pawn roster now that the faction
                // exists. The roster component is idempotent — safe to call.
                GuildRosterWorldComponent.Get()?.TryGenerateRosterOnce();

                Messages.Message(
                    "GuildFaction_FactionAdded".Translate(),
                    new LookTargets(new GlobalTargetInfo(tile)),
                    MessageTypeDefOf.PositiveEvent,
                    historical: true);

                Log.Message($"{GuildFactionMod.LogPrefix} Spawned Guild faction mid-save on tile {tile}.");
            }
            catch (Exception ex)
            {
                Log.Error($"{GuildFactionMod.LogPrefix} Failed to spawn Guild faction: {ex}");
                Messages.Message(
                    "GuildFaction_FactionAddFailed".Translate(),
                    MessageTypeDefOf.NegativeEvent, historical: false);
            }
        }
    }
}
