using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace KeepConverting
{
    public static class KeepConvertingUtils
    {
        public static readonly AbilityDef ConvertDef = DefDatabase<AbilityDef>.GetNamed("Convert", false);
        public static readonly AbilityDef ConvertDefExaltedPriesthood = DefDatabase<AbilityDef>.GetNamed("VME_LeaderConvert", false); // VIE-Memes

        public static Ability GetIdeoAbility(Pawn pawn, AbilityDef def)
        {
            if (def == null) return null;

            // Get ability directly from pawn (this is usually not how ideology abilities work)
            Ability ability = pawn?.abilities?.GetAbility(def);
            if (ability != null) return ability;

            // Get ability from ideo role
            List<Ability> abilities = pawn?.Ideo?.GetRole(pawn)?.AbilitiesFor(pawn);
            return abilities?.FirstOrDefault(roleAbility =>
                roleAbility.def == def &&
                (def.requiredMemes == null || def.requiredMemes.All(m => pawn?.Ideo?.memes?.Contains(m) == true))
            );
        }
    }
}
