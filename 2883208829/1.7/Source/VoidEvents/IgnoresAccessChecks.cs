using System;
using System.Runtime.CompilerServices;

// Same as the Publicizer-generated attribute the original build carried: lets this assembly read the few
// private game members it uses (Tile.biome, TimedDetectionRaids fields, ...).
[assembly: IgnoresAccessChecksTo("Assembly-CSharp")]

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    internal sealed class IgnoresAccessChecksToAttribute : Attribute
    {
        public IgnoresAccessChecksToAttribute(string assemblyName)
        {
            AssemblyName = assemblyName;
        }

        public string AssemblyName { get; }
    }
}
