using Verse;

namespace VoidEvents
{
    /// <summary>The N-4 infection hediff. Once it is terminal nothing a medic does can slow it; only the serums can clear it.</summary>
    public class Hediff_N4Infection : HediffWithComps
    {
        public bool Terminal
        {
            get
            {
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i] is HediffComp_N4Infection infection)
                    {
                        return infection.IsTerminal;
                    }
                }
                return false;
            }
        }

        public override bool TendableNow(bool ignoreTimer = false)
        {
            return !Terminal && base.TendableNow(ignoreTimer);
        }
    }
}
