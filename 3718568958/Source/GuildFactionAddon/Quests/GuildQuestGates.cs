using System.Collections.Generic;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Shared "is one of these already in play?" test for Guild quests that must not
    /// overlap on the home map.
    ///
    /// It counts a quest from the moment it is OFFERED, not from when its pawns spawn.
    /// Both the recruitment duel and the Hero's Visit sit in the quest tab for days
    /// before the player accepts, and their trackers only fill at acceptance, so a
    /// gate on "is one running" let the second be offered while the first was still
    /// waiting, and the player could then accept both.
    /// </summary>
    internal static class GuildQuestGates
    {
        /// <summary>True while a quest carrying a part of type T is on offer or ongoing.</summary>
        internal static bool AnyOfferedOrOngoing<T>() where T : QuestPart
        {
            List<Quest> quests = Find.QuestManager?.QuestsListForReading;
            if (quests == null) return false;

            for (int i = 0; i < quests.Count; i++)
            {
                Quest quest = quests[i];
                if (quest == null) continue;
                if (quest.State != QuestState.NotYetAccepted && quest.State != QuestState.Ongoing) continue;

                List<QuestPart> parts = quest.PartsListForReading;
                for (int j = 0; j < parts.Count; j++)
                    if (parts[j] is T) return true;
            }
            return false;
        }
    }
}
