using RimWorld;
using UnityEngine;
using Verse;



namespace ExtraExplosionEffects
{
    [DefOf]
    public class EEE_DefOfs
    {
        public static FleckDef Fleck_EEE_ExplosionBlast;

        public static FleckDef Fleck_EEE_SmokeDarkened;
        public static FleckDef Fleck_EEE_Soot;

        public static FleckDef Fleck_EEE_DirtBits;
        public static FleckDef Fleck_EEE_StoneBits;

        public static FleckDef Fleck_EEE_ShockWave;
        public static FleckDef Fleck_EEE_RotatingDistortion;

        public static FleckDef Fleck_EEE_BombCrater;
        public static FleckDef Fleck_EEE_BombCrater_Dirt;

        public static FleckDef Fleck_EEE_SparkThrownSlow;

        public static FleckDef Fleck_EEE_SparkThrownSlowOrange;
        public static FleckDef Fleck_EEE_LongSparkThrown;

        public static DamageDef Thermobaric;
        public static DamageDef BombSuper;
    }
    public static class ExplosionEffects
    {
        public static void AssignEffects(IntVec3 cell, Map map, float radius, DamageDef damType, int damAmount, float screenShakeFactor, bool royaltyInstalled)
        {
            if(map == null)
            {
                return;
            }
            Vector3 drawCenter = cell.ToVector3();
            float shockwavePower = 0.2f;

            if (damType == DamageDefOf.Bomb || damType == EEE_DefOfs.Thermobaric || damType == EEE_DefOfs.BombSuper)
            {
                shockwavePower = 1;
                CreateExplosionBlasts(drawCenter, map, radius, damAmount);
                CreateLingeringSmoke(drawCenter, map, radius, damAmount);


                TerrainDef terrain = cell.GetTerrain(map);
                if (terrain.takeFootprints && !terrain.takeSplashes)
                {//soil and sand
                    CreateTerrainBits(drawCenter, map, radius, damAmount, EEE_DefOfs.Fleck_EEE_DirtBits);
                    CreateBurntSoot(drawCenter, map, radius, damAmount, 1);
                    if(damAmount > 50 && (cell.y < 1))
                    { 
                    CreateBulletHole(drawCenter, map, radius, damAmount, EEE_DefOfs.Fleck_EEE_BombCrater_Dirt);
                    }
                }
                else if (terrain.holdSnowOrSand)
                {//concrete and pavement
                    CreateTerrainBits(drawCenter, map, radius, damAmount, EEE_DefOfs.Fleck_EEE_StoneBits);
                    CreateBurntSoot(drawCenter, map, radius, damAmount, 1);
                    if (damAmount > 100 && (cell.y < 1))
                    {
                        CreateBulletHole(drawCenter, map, radius, damAmount, EEE_DefOfs.Fleck_EEE_BombCrater);
                    }
                }

                CreateFastOrangeSparks(drawCenter, map, radius, damAmount);

                if (royaltyInstalled && (damAmount > 300 || radius >= 2))
                {
                    CreateQuake(drawCenter, map, radius * shockwavePower);
                }
                //if(radius >3)
                //{
                //    CreateSmokeRings(drawCenter, map, radius, damAmount);
                //}

            }
            else if (damType == DamageDefOf.Stun && radius >= 1)
            {
                CreateFastWhiteSparks(drawCenter, map, radius, damAmount);
                CreateLongSparks(drawCenter, map, radius, damAmount);
                if (royaltyInstalled)
                {
                    CreateRipples(drawCenter, map, radius);
                }
                
            }
            //else if (damType == DamageDefOf.EMP)
            //{
            //    CreateBlueGlow(drawCenter, map, radius);
            //    CreateFastSparks(drawCenter, map, radius, damAmount);
            //    CreateRipples(drawCenter, map, radius, damAmount);
            //}
        }

        private static void CreateBulletHole(Vector3 loc, Map map, float radius, int damAmount, FleckDef fleck)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, fleck);

            creationData.rotation = Rand.Range(0, 360);
            if (radius < 5)
            {
                creationData.scale = radius / 2.5f;
                creationData.spawnPosition = loc;
                map.flecks.CreateFleck(creationData);
            }
            else
            {
                int count = (int)(radius / 3f);
                for (int i = 0; i< count; i++)
                {
                    creationData.scale = 3;
                    creationData.spawnPosition = loc + new Vector3(Rand.Range(-radius, radius), Rand.Range(-radius, radius), Rand.Range(-radius, radius));
                    map.flecks.CreateFleck(creationData);
                }

            }


        }

        private static void CreateExplosionBlasts(Vector3 loc, Map map, float radius, int damAmount)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_ExplosionBlast);
            int count = (int)(radius * 10); //(int)(damAmount / 5 + radius);
            float offset = radius * 0.85f;
            for (int i = 0; i < count; i++)
            {
                creationData.rotation = Rand.Range(0, 360);
                creationData.rotationRate = Rand.Range(1f, 6f);
                creationData.scale = Rand.Range(0.7f, 1.2f) * radius;
                creationData.spawnPosition = radius > 0.5 ? loc + new Vector3(Rand.Range(-offset, offset), Rand.Range(-offset, offset), Rand.Range(-offset, offset)) : loc;
                map.flecks.CreateFleck(creationData);
            }
        }

        private static void CreateLingeringSmoke(Vector3 loc, Map map, float radius, int damAmount)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_SmokeDarkened);
            int count = 3 + (int)(damAmount / 5 + radius);
            for (int i = 0; i < count; i++)
            {
                creationData.rotation = Rand.Range(0, 360);
                creationData.velocitySpeed = Rand.Range(0.7f, 1.5f);
                creationData.velocityAngle = Rand.Range(-60, 60);
                creationData.rotationRate = Rand.Range(0.7f, 1.2f);
                creationData.scale = Rand.Range(2f, 2.5f) + radius / 2;
                creationData.spawnPosition = loc + new Vector3(Rand.Range(-radius, radius), Rand.Range(-radius, radius), Rand.Range(-radius, radius)) * 1.5f;
                map.flecks.CreateFleck(creationData);
            }
        }

        //private static void CreateSmokeRings(Vector3 loc, Map map, float radius, int damAmount)
        //{
        //    FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, FleckDefOf.DustPuff);
        //    creationData.def.solidTime = radius/2;
        //    creationData.def.fadeOutTime = radius / 4;
        //    int count = 10 + (int)(damAmount / 2 + radius);
        //    int countUp = 10 + (int)(damAmount / 3 + radius/2);
        //    for (int i = 0; i < count; i++)
        //    {
        //        creationData.rotation = Rand.Range(0, 360);
        //        creationData.velocitySpeed = 2f + radius/4;
        //        creationData.velocityAngle = Rand.Range(0, 360);
        //        creationData.rotationRate = 10f;
        //        creationData.scale = Rand.Range(2f, 2.5f) + radius / 2;
        //        creationData.spawnPosition = loc;
        //        map.flecks.CreateFleck(creationData);
        //    }
        //    for (int i = 0; i < countUp; i++)
        //    {
        //        creationData.rotation = Rand.Range(0, 360);
        //        creationData.velocitySpeed = Rand.Range(0.7f, 2.5f);
        //        creationData.velocityAngle = Rand.Range(-60, 60);
        //        creationData.rotationRate = 10f;
        //        creationData.scale = Rand.Range(2f, 2.5f) + radius / 2;
        //        creationData.spawnPosition = loc;
        //        map.flecks.CreateFleck(creationData);
        //    }
        //}

        private static void CreateBurntSoot(Vector3 loc, Map map, float radius, int damAmount, float burntModifier = 1)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_Soot);
            int count = 3 + (int)(radius);
            for (int i = 0; i < count; i++)
            {
                creationData.rotation = Rand.Range(0, 360);
                creationData.scale = (Rand.Range(1f, 1.5f) + radius / 2) * burntModifier;
                creationData.spawnPosition = loc + new Vector3(Rand.Range(-radius, radius), Rand.Range(-radius, radius), Rand.Range(-radius, radius));
                map.flecks.CreateFleck(creationData);
            }
        }
        private static void CreateFastOrangeSparks(Vector3 loc, Map map, float radius, int damAmount)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_SparkThrownSlowOrange);
            int count = (int)(10 + radius * 4 + damAmount / 6);
            for (int i = 0; i < count; i++)
            {
                //creationData.velocitySpeed = Rand.Range(7.6f, 14.2f) + damAmount / 1.5f;
                creationData.velocitySpeed = Rand.Range(0.8f, 1.3f);
                //creationData.airTimeLeft = 0.5f + radius/2;
                creationData.velocityAngle = Rand.Range(0, 360);

                creationData.scale = Rand.Range(0.2f, 0.4f);
                creationData.spawnPosition = loc + new Vector3(Rand.Range(-radius, radius), Rand.Range(-radius, radius), Rand.Range(-radius, radius));
                map.flecks.CreateFleck(creationData);
            }
        }

        private static void CreateFastWhiteSparks(Vector3 loc, Map map, float radius, int damAmount)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_SparkThrownSlow);
            int count = (int)(10 + radius * 5 + damAmount / 2);
            float offset = radius / 2;
            for (int i = 0; i < count; i++)
            {
                creationData.velocitySpeed = Rand.Range(0.8f, 1.3f);
                creationData.velocityAngle = Rand.Range(0, 360);

                creationData.scale = Rand.Range(0.2f, 0.4f);
                creationData.spawnPosition = loc + new Vector3(Rand.Range(-offset, offset), Rand.Range(-offset, offset), Rand.Range(-offset, offset));
                map.flecks.CreateFleck(creationData);
            }
        }

        private static void CreateTerrainBits(Vector3 loc, Map map, float radius, int damAmount, FleckDef fleck)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, fleck);
            //creationData.def.solidTime += radius;
            int count = damAmount / 2 + (int)radius;
            for (int i = 0; i < count; i++)
            {
                creationData.velocitySpeed = Rand.Range(3.5f, 6f) + radius * 2;
                creationData.rotation = Rand.Range(0, 360);
                creationData.airTimeLeft = 1.1f + radius * Rand.Range(0.9f, 1.1f);
                creationData.velocityAngle = Rand.Range(0, 360);
                creationData.rotationRate = Rand.Range(80, 150);
                creationData.scale = Rand.Range(0.8f, 1.2f);
                creationData.spawnPosition = loc + new Vector3(Rand.Range(-radius, radius), Rand.Range(-radius, radius), Rand.Range(-radius, radius));
                map.flecks.CreateFleck(creationData);
            }
        }

        private static void CreateLongSparks(Vector3 loc, Map map, float radius, int damAmount)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_LongSparkThrown);
            int count = damAmount / 5 + (int)radius*2;
            for (int i = 0; i < count; i++)
            {
                creationData.velocitySpeed = Rand.Range(10.5f, 12f) + radius * 2;
                creationData.velocityAngle = Rand.Range(0, 360);
                creationData.rotation = creationData.velocityAngle;
                creationData.rotationRate = Rand.Range(0.1f, 0.5f);
                creationData.scale = Rand.Range(0.5f, 2f);
                creationData.spawnPosition = loc;
                map.flecks.CreateFleck(creationData);
            }
        }

        private static void CreateQuake(Vector3 loc, Map map, float radius)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_ShockWave);
            creationData.def.graphicData.drawSize.x = radius * 1.7f;
            creationData.def.graphicData.drawSize.y = radius * 1.7f;
            creationData.spawnPosition = loc;
            map.flecks.CreateFleck(creationData);

        }

        // EMP

        private static void CreateRipples(Vector3 loc, Map map, float radius)
        {
            FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_RotatingDistortion);

            creationData.def.graphicData.drawSize.x = radius * 2;
            creationData.def.graphicData.drawSize.y = radius * 2;

            creationData.rotationRate = Rand.Range(0.1f, 0.5f);
            creationData.scale = Rand.Range(0.8f, 1.2f);
            creationData.spawnPosition = loc;
            map.flecks.CreateFleck(creationData);

        }

        //private static void CreateBlueGlow(Vector3 loc, Map map, float radius)
        //{
        //    FleckCreationData creationData = FleckMaker.GetDataStatic(loc, map, EEE_DefOfs.Fleck_EEE_BlueGlow);
        //    creationData.scale = radius*4;
        //    creationData.spawnPosition = loc;
        //    for(int i = 0; i < 4; i++)
        //    {
        //        map.flecks.CreateFleck(creationData);
        //    }

        //}
    }
    }
