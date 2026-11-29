using UnityEngine;
using Verse;

namespace DayCounter
{
    public class DayMod : Mod
    {
        public static DaySettings Settings;
        public static ModContentPack ModContent;

        public DayMod(ModContentPack content)
            : base(content)
        {
            Settings = GetSettings<DaySettings>();
            ModContent = content;
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            if (Settings == null)
            {
                Log.Error("[DayCounter] DaySettings is null.");
                return;
            }

            Settings.DoWindowContents(inRect);
            base.DoSettingsWindowContents(inRect);
        }

        public override string SettingsCategory() => DayData.ModName;

        public override void WriteSettings()
        {
            Settings.WriteSettings();
            base.WriteSettings();
        }
    }
}
