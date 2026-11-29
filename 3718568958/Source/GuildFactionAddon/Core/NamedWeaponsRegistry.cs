using System.Collections.Generic;
using RimWorld;
using Verse;

namespace GuildFactionAddon
{
    /// <summary>
    /// Game-scope dictionary mapping a Thing's persistent ID number to a
    /// custom display name. Used to give specific weapons unique names
    /// (e.g. Arthur's "Excalibur") without mutating their ThingDef or
    /// injecting comps at runtime.
    ///
    /// Looked up by the LabelNoCount Harmony patch every time the game
    /// renders that thing's label, so reads must be cheap (single dict lookup).
    /// Survives save/load via Scribe_Collections.
    /// </summary>
    public class NamedWeaponsRegistry : GameComponent
    {
        private Dictionary<int, string> names = new Dictionary<int, string>();
        private List<int> _scribeKeys;
        private List<string> _scribeVals;

        public NamedWeaponsRegistry(Game game) { }

        public static NamedWeaponsRegistry Get()
        {
            return Current.Game?.GetComponent<NamedWeaponsRegistry>();
        }

        public void Register(Thing thing, string name)
        {
            if (thing == null || string.IsNullOrEmpty(name)) return;
            names[thing.thingIDNumber] = name;
        }

        public bool TryGetName(int thingID, out string name)
        {
            return names.TryGetValue(thingID, out name);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(
                ref names, "names",
                LookMode.Value, LookMode.Value,
                ref _scribeKeys, ref _scribeVals);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && names == null)
                names = new Dictionary<int, string>();
        }
    }
}
