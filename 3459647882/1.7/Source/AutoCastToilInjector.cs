using RimWorld;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace AutoCastSpecialistCommands
{
    public static class AutoCastToilInjector
    {
        public static void Inject(JobDriver driver, ref IEnumerable<Toil> __result, AbilityDef abilityDef, bool settingEnabled)
        {
            if (!settingEnabled || driver == null || abilityDef == null)
                return;

            Pawn pawn = driver.pawn;
            if (pawn == null)
                return;

            Ability ability = AutoCastSpecialistCommandsUtils.GetIdeoAbility(pawn, abilityDef);
            if (ability == null || !ability.CanCast)
                return;

            IEnumerable<Toil> safeResult = __result ?? [];
            List<Toil> toils = [.. safeResult];

            Toil autoCastToil = AutoCastSpecialistCommandsUtils.CreateAutoCastToil(pawn, ability);
            if (autoCastToil == null)
                return;

            int insertIndex = toils.FindIndex(t => t.defaultCompleteMode == ToilCompleteMode.Never);
            if (insertIndex < 0)
                insertIndex = 0;
            toils.Insert(insertIndex, autoCastToil);

            __result = toils;
        }
    }
}
