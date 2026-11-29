using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VoidEvents
{
    /// <summary>Small helpers for the gore, spore, smoke and sound effects shared by the monsters.</summary>
    public static class MutantFx
    {
        private static ThingDef ichor;
        private static ThingDef slime;
        private static ThingDef bile;
        private static readonly Dictionary<string, SoundDef> sounds = new Dictionary<string, SoundDef>();

        public static readonly Color IchorColor = new Color(0.36f, 0.55f, 0.16f, 0.85f);
        public static readonly Color BloodColor = new Color(0.45f, 0.04f, 0.04f, 0.9f);
        public static readonly Color BoneColor = new Color(0.82f, 0.78f, 0.66f, 0.8f);
        public static readonly Color SporeColor = new Color(0.30f, 0.34f, 0.12f, 0.55f);
        public static readonly Color DustColor = new Color(0.46f, 0.41f, 0.34f, 0.55f);

        private static ThingDef Ichor => ichor ?? (ichor = DefDatabase<ThingDef>.GetNamedSilentFail("Filth_BloodInsect") ?? ThingDefOf.Filth_Blood);
        private static ThingDef Slime => slime ?? (slime = DefDatabase<ThingDef>.GetNamedSilentFail("Filth_Slime") ?? ThingDefOf.Filth_Blood);
        private static ThingDef Bile => bile ?? (bile = DefDatabase<ThingDef>.GetNamedSilentFail("Filth_CorpseBile") ?? ThingDefOf.Filth_Blood);

        public static void Puff(Map map, Vector3 loc, float scale, Color color)
        {
            if (map != null && loc.ShouldSpawnMotesAt(map))
            {
                FleckMaker.ThrowDustPuffThick(loc, map, scale, color);
            }
        }

        public static void Smoke(Map map, Vector3 loc, float size)
        {
            if (map != null && loc.ShouldSpawnMotesAt(map))
            {
                FleckMaker.ThrowSmoke(loc, map, size);
            }
        }

        /// <summary>Random point within <paramref name="radius"/> cells of the centre, on the ground.</summary>
        public static Vector3 Around(Vector3 centre, float radius)
        {
            Vector2 r = Rand.InsideUnitCircle * radius;
            return new Vector3(centre.x + r.x, centre.y, centre.z + r.y);
        }

        public static void Ichors(Map map, IntVec3 cell, int count) => Splat(map, cell, Ichor, count);
        public static void Blood(Map map, IntVec3 cell, int count) => Splat(map, cell, ThingDefOf.Filth_Blood, count);
        public static void Slimes(Map map, IntVec3 cell, int count) => Splat(map, cell, Slime, count);
        public static void Biles(Map map, IntVec3 cell, int count) => Splat(map, cell, Bile, count);

        public static void Splat(Map map, IntVec3 cell, ThingDef filth, int count)
        {
            if (map == null || filth == null || !cell.InBounds(map))
            {
                return;
            }
            FilthMaker.TryMakeFilth(cell, map, filth, count);
        }

        // ------------------------------------------------------------------ view

        /// <summary>True if the cell is on the map the player is looking at and within <paramref name="margin"/> cells of the screen.</summary>
        public static bool NearView(Map map, IntVec3 cell, int margin)
        {
            if (map == null || Current.ProgramState != ProgramState.Playing || Find.CurrentMap != map)
            {
                return false;
            }
            return Find.CameraDriver.CurrentViewRect.ExpandedBy(margin).Contains(cell);
        }

        /// <summary>Distance in cells from the middle of the screen.</summary>
        public static float DistanceFromView(IntVec3 cell)
        {
            return (cell - Find.CameraDriver.MapPosition).LengthHorizontal;
        }

        /// <summary>Shakes the screen if the cell is on it. <paramref name="strength"/> is the magnitude vanilla uses (an explosion is roughly 0.1 to 0.2).</summary>
        public static void Shake(Map map, IntVec3 cell, float strength)
        {
            float setting = VoidSettings.MonsterCameraShake;
            if (strength <= 0f || setting <= 0f || !NearView(map, cell, 0))
            {
                return;
            }
            float closeness = Mathf.Clamp01(1f - DistanceFromView(cell) / 32f);
            if (closeness > 0f)
            {
                Find.CameraDriver.shaker.DoShake(strength * setting * closeness);
            }
        }

        // ------------------------------------------------------------------ flecks

        /// <summary>Throws a fleck. Speed is in cells per second; the angle is a compass angle like the rest of the game (0 = north).</summary>
        public static void Fleck(Map map, FleckDef def, Vector3 loc, float scale, float angle, float speed, float spin, Color? color)
        {
            if (map == null || def == null || !loc.ShouldSpawnMotesAt(map))
            {
                return;
            }
            FleckCreationData data = FleckMaker.GetDataStatic(loc, map, def, scale);
            data.rotation = Rand.Range(0f, 360f);
            data.rotationRate = spin;
            data.velocityAngle = angle;
            data.velocitySpeed = speed;
            if (color.HasValue)
            {
                data.instanceColor = color.Value;
            }
            map.flecks.CreateFleck(data);
        }

        /// <summary>A fleck that stays where it is.</summary>
        public static void Still(Map map, FleckDef def, Vector3 loc, float scale, Color? color = null)
        {
            Fleck(map, def, loc, scale, 0f, 0f, 0f, color);
        }

        // ------------------------------------------------------------------ sound

        /// <summary>
        /// Plays a sound at a place. Silent if the sound does not exist. Scaled by the player's monster-sound setting
        /// unless <paramref name="monsterVolume"/> is false (weapon sounds are not monster sounds).
        /// </summary>
        public static void Sound(string defName, IntVec3 cell, Map map, float volume = 1f, bool monsterVolume = true)
        {
            if (map == null || string.IsNullOrEmpty(defName))
            {
                return;
            }
            float setting = (monsterVolume ? VoidSettings.MonsterSoundVolume : 1f) * volume;
            if (setting <= 0.01f)
            {
                return;
            }
            if (!sounds.TryGetValue(defName, out SoundDef def))
            {
                def = DefDatabase<SoundDef>.GetNamedSilentFail(defName);
                sounds[defName] = def;
            }
            if (def == null)
            {
                return;
            }
            SoundInfo info = SoundInfo.InMap(new TargetInfo(cell, map), MaintenanceType.None);
            info.volumeFactor = setting;
            def.PlayOneShot(info);
        }

        public static void Sound(SoundDef def, IntVec3 cell, Map map, float volume = 1f, bool monsterVolume = true)
        {
            if (def == null || map == null)
            {
                return;
            }
            Sound(def.defName, cell, map, volume, monsterVolume);
        }
    }
}
