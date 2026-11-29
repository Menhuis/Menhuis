using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.Compatibility
{
    /// <summary>
    /// Compatibility patches for Simple Sidearms.
    /// Affects: Weapon swap speed, sidearm capacity
    /// 
    /// Stat Mappings:
    /// - DEX → Faster weapon switching
    /// - STR → Can carry more sidearms (via mass capacity)
    /// </summary>
    public static class SimpleSidearmsCompatibility
    {
        private static bool initialized = false;
        
        public static void Initialize()
        {
            if (initialized) return;
            
            try
            {
                initialized = true;
                Log.Message("[Isekai Leveling] Simple Sidearms compatibility initialized successfully.");
            }
            catch (Exception ex)
            {
                Log.Error($"[Isekai Leveling] Error initializing Simple Sidearms compatibility: {ex}");
                throw;
            }
        }
        
        public static void ApplyStatEffects(Pawn pawn, IsekaiComponent comp)
        {
            pawn.health?.capacities?.Notify_CapacityLevelsDirty();
        }

        // ── Weapon-memory sync for authored NPCs ────────────────────────────────
        //
        // Simple Sidearms already covers hostile NPCs on its own: it postfixes
        // PawnGenerator.GenerateGearFor for EVERY pawn generated with a primary weapon
        // (raiders, visitors, bounty targets, duel rivals alike), rolling extra weapons
        // into the inventory at its SidearmSpawnChance (default 50%) and registering them
        // in a CompSidearmMemory. NPCs then swap between them in combat.
        //
        // What it cannot see is US replacing a primary AFTER generation, the way the duel
        // rival's signature weapon and the Character Forge's spec weapon do: the memory
        // still describes the weapon the kind rolled. These two calls close that gap,
        // reflection-only so the assembly loads without Simple Sidearms installed.

        private static bool memberInit;
        private static System.Reflection.MethodInfo miGetMemory;      // CompSidearmMemory.GetMemoryCompForPawn(Pawn, bool)
        private static System.Reflection.MethodInfo miInformPrimary;  // InformOfAddedPrimary(Thing)
        private static System.Reflection.MethodInfo miInformSidearm;  // InformOfAddedSidearm(Thing)

        private static void EnsureMembers()
        {
            if (memberInit) return;
            memberInit = true;
            try
            {
                var type = HarmonyLib.AccessTools.TypeByName("SimpleSidearms.rimworld.CompSidearmMemory");
                if (type == null) return;
                miGetMemory = HarmonyLib.AccessTools.Method(type, "GetMemoryCompForPawn");
                miInformPrimary = HarmonyLib.AccessTools.Method(type, "InformOfAddedPrimary");
                miInformSidearm = HarmonyLib.AccessTools.Method(type, "InformOfAddedSidearm");
            }
            catch { }
        }

        /// <summary>
        /// Put a weapon in the pawn's inventory as a deliberate sidearm. With Simple
        /// Sidearms active it is registered in the pawn's weapon memory, so the NPC swap
        /// logic knows to draw it; without SS it still rides along as loot. This is how
        /// authored NPCs get a REAL backup instead of whatever the kind's inventory rolled
        /// (a duelist once drew a beer bottle in melee; the bottle counts as a weapon and
        /// SS will politely prefer it to fists).
        /// </summary>
        public static void GiveSidearm(Pawn pawn, Thing weapon)
        {
            try
            {
                if (pawn?.inventory?.innerContainer == null || weapon == null) return;
                if (!pawn.inventory.innerContainer.TryAdd(weapon)) { weapon.Destroy(); return; }

                if (!ModCompatibility.SimpleSidearmsActive) return;
                EnsureMembers();
                if (miGetMemory == null || miInformSidearm == null) return;
                object memory = miGetMemory.Invoke(null, new object[] { pawn, true });
                if (memory != null) miInformSidearm.Invoke(memory, new object[] { weapon });
            }
            catch { }
        }

        /// <summary>
        /// Tell Simple Sidearms this pawn's primary changed hands. Call after any
        /// post-generation equipment swap, or the sidearm memory keeps describing the
        /// weapon the pawn no longer holds.
        /// </summary>
        public static void InformAddedPrimary(Pawn pawn, Thing weapon)
        {
            try
            {
                if (!ModCompatibility.SimpleSidearmsActive || pawn == null || weapon == null) return;
                EnsureMembers();
                if (miGetMemory == null || miInformPrimary == null) return;
                object memory = miGetMemory.Invoke(null, new object[] { pawn, true });
                if (memory != null) miInformPrimary.Invoke(memory, new object[] { weapon });
            }
            catch { }
        }

        /// <summary>
        /// Remove every weapon from the pawn's INVENTORY. For pawns that are unarmed by
        /// design (the Fist duelist): Simple Sidearms granted them backup weapons at
        /// generation, and with those in the bag its NPC logic would politely re-arm the
        /// monk mid-duel. Destroying the pawn's equipment is not enough; the bag is where
        /// the sidearms live.
        /// </summary>
        public static void StripInventoryWeapons(Pawn pawn)
        {
            try
            {
                var inv = pawn?.inventory?.innerContainer;
                if (inv == null) return;
                for (int i = inv.Count - 1; i >= 0; i--)
                {
                    Thing t = inv[i];
                    if (t?.def != null && (t.def.IsWeapon && !t.def.IsApparel))
                    {
                        inv.Remove(t);
                        t.Destroy();
                    }
                }
            }
            catch { }
        }
        
        /// <summary>
        /// DEX improves weapon swap speed.
        /// Each DEX above 5 = +1% faster swap
        /// At 100 DEX = +95% faster weapon switching
        /// </summary>
        public static float GetWeaponSwapSpeedMultiplier(IsekaiComponent comp)
        {
            if (comp?.stats == null) return 1f;
            int dexStat = comp.stats.dexterity;
            float bonus = (dexStat - 5) * 0.01f;
            return 1f + Mathf.Clamp(bonus, -0.04f, 1.0f);
        }
    }
}
