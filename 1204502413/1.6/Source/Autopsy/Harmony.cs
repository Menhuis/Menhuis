using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Autopsy
{
    
    [StaticConstructorOnStartup]
    internal static class HarmonyPatches
    {
        static HarmonyPatches()
        {
            var har = new Harmony("rimworld.Smuffle.HarvestOrgansPostMortem");
            har.PatchAll(Assembly.GetExecutingAssembly());
        }
    }
}
