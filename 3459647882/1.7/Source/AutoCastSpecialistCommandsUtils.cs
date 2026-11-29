using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;

namespace AutoCastSpecialistCommands
{
    public static class AutoCastSpecialistCommandsUtils
    {
        public static Ability GetIdeoAbility(Pawn pawn, AbilityDef def)
        {
            if (def == null)
                return null;

            // Get ability directly from pawn (this is usually not how ideology abilities work)
            Ability ability = pawn?.abilities?.GetAbility(def);
            if (ability != null)
                return ability;

            // Get ability from ideo role
            List<Ability> abilities = pawn?.Ideo?.GetRole(pawn)?.AbilitiesFor(pawn);
            return abilities?.FirstOrDefault(roleAbility =>
                roleAbility.def == def &&
                (def.requiredMemes == null || def.requiredMemes.All(m => pawn?.Ideo?.memes?.Contains(m) == true))
            );
        }

        public static Toil CreateAutoCastToil(Pawn pawn, Ability ability)
        {
            if (ability == null || pawn == null || ability.verb == null)
                return null;

            return new Toil
            {
                initAction = () =>
                {
#if DEBUG
                    Log.Message($"[AutoCastSpecialistCommands] Auto-casting {ability.def.defName} on {pawn.LabelShort} - CanCast: {ability.CanCast}");
#endif
                    if (ability.CanCast)
                    {
                        bool result = ability.verb.TryStartCastOn(pawn);
#if DEBUG
                        Log.Message($"[AutoCastSpecialistCommands] TryStartCastOn returned: {result} for {ability.def.defName} on {pawn.Name}");
#endif
                    }
                },
                defaultCompleteMode = ToilCompleteMode.Instant
            };
        }
    }
}
