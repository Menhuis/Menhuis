using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using IsekaiLeveling.Abilities;

namespace IsekaiLeveling.UI
{
    /// <summary>
    /// Provides Isekai ability gizmos for player pawns (invoked from Patch_AddAbilityGizmos).
    ///
    /// [StaticConstructorOnStartup] is REQUIRED because this type holds a Texture2D field.
    /// Unity can only create textures on the main thread, and RimWorld's startup type scan runs
    /// in PARALLEL — without the attribute it warns that the asset could be loaded off-thread.
    /// The attribute makes RimWorld run this static initializer on the main thread after all
    /// content is loaded, so the icon is resolved exactly once, safely.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class IsekaiGizmoProvider
    {
        private static readonly Texture2D AuraPressureIcon =
            ContentFinder<Texture2D>.Get("UI/Isekai_AuraPressure", false) ?? TexCommand.DesirePower;

        public static IEnumerable<Gizmo> GetGizmos(Pawn pawn)
        {
            var comp = IsekaiComponent.GetCached(pawn);
            if (comp == null) yield break;

            // ── Aura Pressure (Conqueror's Haki) — rank S and up ──
            if (AuraFeel.RankAllows(comp))
            {
                float range = AuraFeel.RangeFor(comp.GetRank());
                var cmd = new Command_AuraPressure
                {
                    caster = pawn,
                    range = range,
                    defaultLabel = "Isekai_AuraFeel_Label".Translate(),
                    defaultDesc = "Isekai_AuraFeel_Desc".Translate()
                        + "\n\n" + "Isekai_AuraFeel_RangeLine".Translate(range.ToString("0")),
                    icon = AuraPressureIcon,
                    action = () => AuraFeel.Activate(pawn, comp),
                };

                int cd = AuraFeel.CooldownRemaining(comp);
                if (cd > 0)
                    cmd.Disable("Isekai_AuraFeel_Cooldown".Translate(cd.ToStringTicksToPeriod()));
                // IsStunned matters because Aura Pressure stuns its victims instead of downing
                // them (a downed pawn reads as a casualty to raids and quests). A pawn caught in
                // an enemy impulse is therefore NOT Downed, and without this the button would
                // stay lit while AuraFeel.CanUseNow silently refused to fire.
                else if (pawn.Downed || !pawn.Spawned || AuraFeel.IsStunned(pawn))
                    cmd.Disable("Isekai_AuraFeel_Unavailable".Translate());

                yield return cmd;
            }
        }
    }
}
