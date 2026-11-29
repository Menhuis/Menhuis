using System.Reflection;
using HarmonyLib;
using Verse;

namespace GrazeUp
{
    [StaticConstructorOnStartup]
    public class GrazeUpSetup
    {
        static GrazeUpSetup()
        {
            var harmony = new Harmony("kittahkhan.grazeup");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
        }
    }
}
