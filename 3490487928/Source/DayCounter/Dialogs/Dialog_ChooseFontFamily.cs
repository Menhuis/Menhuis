using DayCounter.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DayCounter.Dialogs
{
    public class Dialog_ChooseFontFamily(Action<string> onChoose, string current = null) : Dialog_ChooseInterface(onChoose, current)
    {
        private static List<string> m_CachedOSFontNames;
        private static List<string> OSFontNames
        {
            get
            {
                if (m_CachedOSFontNames == null)
                {
                    try
                    {
                        m_CachedOSFontNames = [.. Font.GetOSInstalledFontNames()];
                    }
                    finally
                    {
                        m_CachedOSFontNames ??= [];
                    }
                }

                return m_CachedOSFontNames;
            }
        }

        public override List<string> InitialValues => [.. OSFontNames];

        public override string HeaderLabel => DayData.Label_FontFamily;

        public override string DefaultValue => DayData.Label_DefaultFont;

        public override IEnumerable<string> WhereShowable(IEnumerable<string> list) =>
            list.Where(fontName => !fontName.ToUpper().Contains("BOLD"))
                .Where(fontName => !fontName.ToUpper().Contains("ITALIC"));
    }
}
