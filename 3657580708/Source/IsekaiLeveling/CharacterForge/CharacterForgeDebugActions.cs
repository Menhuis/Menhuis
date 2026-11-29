using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace IsekaiLeveling.CharacterForge
{
    /// <summary>
    /// Dev Mode &gt; Debug Actions &gt; Isekai. The forge's four verbs: edit, spawn,
    /// capture, lock.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class CharacterForgeDebugActions
    {
        /// <summary>Click any humanlike to open the live editor on them.</summary>
        [DebugAction("Isekai", "Character Forge: edit pawn",
            actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void EditPawn(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
            {
                Messages.Message("Select a humanlike pawn.", MessageTypeDefOf.RejectInput);
                return;
            }
            Find.WindowStack.Add(new Window_CharacterForge(pawn));
        }

        /// <summary>
        /// Spawn any IsekaiCharacterDef in the database at the map centre — the smoke test
        /// for defs an addon ships: if it spawns wrong here, it will spawn wrong in the
        /// addon's quest too.
        /// </summary>
        [DebugAction("Isekai", "Character Forge: spawn character def...",
            actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void SpawnCharacterDef()
        {
            var defs = DefDatabase<IsekaiCharacterDef>.AllDefsListForReading;
            if (defs.Count == 0)
            {
                Messages.Message("No IsekaiCharacterDefs are loaded. See Defs/Misc/IsekaiCharacterExample.xml for the schema.",
                    MessageTypeDefOf.RejectInput);
                return;
            }

            var options = new List<DebugMenuOption>();
            foreach (IsekaiCharacterDef def in defs.OrderBy(d => d.defName))
            {
                IsekaiCharacterDef captured = def;
                options.Add(new DebugMenuOption(captured.defName, DebugMenuOptionMode.Action, () =>
                {
                    Map map = Find.CurrentMap;
                    if (map == null) return;
                    Pawn pawn = IsekaiCharacterForge.Generate(captured.defName, map.Tile);
                    if (pawn == null)
                    {
                        Messages.Message($"Generation failed for {captured.defName}; see the log.", MessageTypeDefOf.RejectInput);
                        return;
                    }
                    IntVec3 cell = DropCellFinder.TradeDropSpot(map);
                    GenSpawn.Spawn(pawn, cell, map);
                    Messages.Message($"Spawned {pawn.LabelShortCap} (locked).", pawn, MessageTypeDefOf.TaskCompletion);
                }));
            }
            Find.WindowStack.Add(new Dialog_DebugOptionListLister(options));
        }

        /// <summary>
        /// Click a pawn to copy them to the clipboard as a ready-to-paste character def.
        /// The authoring loop: dress the character in play, capture, paste into the addon.
        /// </summary>
        [DebugAction("Isekai", "Character Forge: capture pawn to XML",
            actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void CapturePawn(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null || !pawn.RaceProps.Humanlike) return;
            var spec = IsekaiCharacterForge.Capture(pawn);
            if (spec == null) return;

            string defName = "MyMod_" + pawn.LabelShort.Replace(" ", "");
            string xml = IsekaiCharacterForge.ExportXml(spec, defName);
            UnityEngine.GUIUtility.systemCopyBuffer = xml;
            Log.Message("[Isekai Forge] Captured character def:\n" + xml);
            Messages.Message($"{pawn.LabelShortCap} captured to clipboard (and the log).",
                MessageTypeDefOf.TaskCompletion, historical: false);
        }

        /// <summary>Flip the authored lock on a pawn without opening the editor.</summary>
        [DebugAction("Isekai", "Character Forge: toggle lock",
            actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void ToggleLock(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null || !pawn.RaceProps.Humanlike) return;
            bool now = !IsekaiCharacterForge.IsLocked(pawn);
            IsekaiCharacterForge.SetLocked(pawn, now);
            Messages.Message($"{pawn.LabelShortCap}: forge lock {(now ? "ON — generators stand down" : "OFF")}.",
                pawn, MessageTypeDefOf.TaskCompletion, historical: false);
        }
    }
}
