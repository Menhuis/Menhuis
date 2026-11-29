using HarmonyLib;
using System.Collections.Generic;
using Verse;

namespace ExplosionEffects
{

    [HarmonyPatch(typeof(GenExplosion), "DoExplosion")]
    public class Patch
    {
        public static void Postfix(IntVec3 center, Map map, float radius, DamageDef damType, Thing instigator, int damAmount = -1, float armorPenetration = -1f, SoundDef explosionSound = null, ThingDef weapon = null, ThingDef projectile = null, Thing intendedTarget = null, ThingDef postExplosionSpawnThingDef = null, float postExplosionSpawnChance = 0f, int postExplosionSpawnThingCount = 1, GasType? postExplosionGasType = null, bool applyDamageToExplosionCellsNeighbors = false, ThingDef preExplosionSpawnThingDef = null, float preExplosionSpawnChance = 0f, int preExplosionSpawnThingCount = 1, float chanceToStartFire = 0f, bool damageFalloff = false, float? direction = null, List<Thing> ignoredThings = null, FloatRange? affectedAngle = null, bool doVisualEffects = true, float propagationSpeed = 1f, float excludeRadius = 0f, bool doSoundEffects = true, ThingDef postExplosionSpawnThingDefWater = null, float screenShakeFactor = 1f)
        {
            ExtraExplosionEffects.ExplosionEffects.AssignEffects(center, map, radius, damType, damAmount, screenShakeFactor, ModLister.RoyaltyInstalled);
        }
    }

    [HarmonyPatch(typeof(CombatExtended.GenExplosionCE), "DoExplosion")]
    public class CEPatch
    {
        public static void Postfix(IntVec3 center, Map map, float radius, DamageDef damType, Thing instigator, int damAmount = -1, float armorPenetration = -1f, SoundDef explosionSound = null, ThingDef weapon = null, ThingDef projectile = null, Thing intendedTarget = null, ThingDef postExplosionSpawnThingDef = null, float postExplosionSpawnChance = 0f, int postExplosionSpawnThingCount = 1, GasType? postExplosionGasType = null, bool applyDamageToExplosionCellsNeighbors = false, ThingDef preExplosionSpawnThingDef = null, float preExplosionSpawnChance = 0f, int preExplosionSpawnThingCount = 1, float chanceToStartFire = 0f, bool damageFalloff = false, float? direction = null, List<Thing> ignoredThings = null, FloatRange? affectedAngle = null, bool doVisualEffects = true, float propagationSpeed = 1f, float excludeRadius = 0f, bool doSoundEffects = true, ThingDef postExplosionSpawnThingDefWater = null, float screenShakeFactor = 1f)
        {
            ExtraExplosionEffects.ExplosionEffects.AssignEffects(center, map, radius, damType, damAmount, screenShakeFactor, ModLister.RoyaltyInstalled);
        }
    }

    public class ExplosionEffects : Mod
    {
        public ExplosionEffects(ModContentPack content) : base(content)
        {
            var harmony = new Harmony("ExplosionEffects.patch");
            var harmonyCE = new Harmony("ExplosionEffects.CEPatch");
            harmonyCE.PatchAll();
            harmony.PatchAll();

        }
    }
}
