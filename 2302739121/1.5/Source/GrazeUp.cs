using UnityEngine;
using Verse;

namespace GrazeUp
{
    public class GrazeUp : Mod
    {
        public static GrazeUpSettings settings;

        public GrazeUp(
            ModContentPack pack
        ) : base(pack) {
            settings = GetSettings<GrazeUpSettings>();
        }

        public override void DoSettingsWindowContents(
            Rect inRect
        ) {
            base.DoSettingsWindowContents(inRect);
            settings.DoSettingsWindowContents(inRect);
        }

        public override string SettingsCategory()
        {
            return "GU_Title".Translate();
        }
    }
}
