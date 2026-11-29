using Verse;

namespace VoidEvents
{
    /// <summary>
    /// Put on a PawnKindDef whose pawns are meant to live (and be generated) well beyond the vanilla 100 year cap.
    /// </summary>
    public class PawnKindLongevity : DefModExtension
    {
        /// <summary>
        /// Life expectancy in years used for every age based roll (old-age injuries, birthday ailments, old-age
        /// deaths, age stat curves) for pawns of this kind. 0 = no override.
        /// </summary>
        public float lifeExpectancy;

        /// <summary>
        /// Approximate share (0..1) of generated pawns that should be older than the end of the race's vanilla
        /// age curve (100 years for humans). Only has an effect when the kind's maxGenerationAge is above that.
        /// </summary>
        public float oldAgeShare = 0.25f;
    }
}
