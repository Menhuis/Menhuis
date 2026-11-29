using RimWorld;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    /// <summary>Shared rules for the Stalker's breathing/ambience.</summary>
    public static class StalkerAudio
    {
        private const int HostileCheckIntervalFrames = 15;

        private static int lastCheckFrame = -HostileCheckIntervalFrames;
        private static Map lastCheckMap;
        private static bool lastCheckResult;

        /// <summary>
        /// A Stalker that belongs to the player or to anybody who is not hostile to the player (tamed, allied) is
        /// "calm": it gets the quiet positional breathing, and it never hushes the rest of the map's ambience.
        /// </summary>
        public static bool IsCalm(Pawn pawn)
        {
            Faction faction = pawn.Faction;
            return faction != null && !faction.HostileTo(Faction.OfPlayer);
        }

        /// <summary>True when the sound is one of the Stalker's own breathing loops.</summary>
        public static bool IsStalkerSound(SoundDef def)
        {
            var props = VoidDefOf.RH_DF2_Stalker?.race?.GetCompProperties<CompProperties_AmbientSound>();
            return props != null && (def == props.ambientSound || def == props.calmAmbientSound);
        }

        /// <summary>Is there a living, spawned, non-calm Stalker on the map? Throttled: this is asked once per sustainer per frame.</summary>
        public static bool HostileStalkerPresent(Map map)
        {
            int frame = Time.frameCount;
            if (map == lastCheckMap && frame - lastCheckFrame < HostileCheckIntervalFrames && frame >= lastCheckFrame)
            {
                return lastCheckResult;
            }

            bool found = false;
            var stalkers = map.listerThings.ThingsOfDef(VoidDefOf.RH_DF2_Stalker.race);
            for (int i = 0; i < stalkers.Count; i++)
            {
                if (stalkers[i] is Pawn pawn && !pawn.Dead && pawn.Spawned && !IsCalm(pawn))
                {
                    found = true;
                    break;
                }
            }

            lastCheckFrame = frame;
            lastCheckMap = map;
            lastCheckResult = found;
            return found;
        }
    }
}
