using UnityEngine;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Static cache for the custom Quest Board UI textures shipped under
    /// Textures/QuestBoardUI/. Loaded once at startup so the dialog never
    /// allocates during draw.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class GuildQuestBoardTextures
    {
        public static readonly Texture2D Background   = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0009_WindowBG-BG", reportFailure: false);
        public static readonly Texture2D GuildIconBig = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0000_GUILD-icon--big", reportFailure: false);
        public static readonly Texture2D RankFrame    = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0001_RANK-frame", reportFailure: false);
        public static readonly Texture2D AcceptButton = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0002_ACCEPT-button", reportFailure: false);
        public static readonly Texture2D XpIcon       = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0003_XP-icon", reportFailure: false);
        public static readonly Texture2D SilverIcon   = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0004_SILVER-icon", reportFailure: false);
        public static readonly Texture2D HuntIcon     = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0005_HUNT-icon", reportFailure: false);
        public static readonly Texture2D RowBanner    = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0006_Banner", reportFailure: false);
        public static readonly Texture2D GuildIcon    = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0007_GUILD-icon", reportFailure: false);
        public static readonly Texture2D CloseButton  = ContentFinder<Texture2D>.Get("QuestBoardUI/QuestBoardUI_0008_CLOSE-button", reportFailure: false);

        // Faction crest (also used by the Settlement gizmo).
        public static readonly Texture2D GizmoIcon    = ContentFinder<Texture2D>.Get("GuildFactionIcon", reportFailure: false)
                                                     ?? GuildIcon;
    }
}
