using RimWorld;
using RimWorld.Planet;
using Verse;

namespace VoidEvents
{
    [StaticConstructorOnStartup]
    public static class VoidUtils
    {
        static VoidUtils()
        {
            // Monsters that use this mod's body defs count as animals (see RaceProperties_Animal_Patch).
            foreach (var body in DefDatabase<BodyDef>.AllDefsListForReading)
            {
                if (body.modContentPack == VoidMod.modPack)
                {
                    RaceProperties_Animal_Patch.rhBodies.Add(body);
                }
            }
        }

        // Referenced from the enlistment option defs (EnlistmentOptions_Void.xml) by name.
        public static void ActivateDefencePactProtocol()
        {
            Current.Game.GetComponent<VoidGameComp>().defencePactProtocolTicks = Find.TickManager.TicksGame + GenDate.TicksPerDay;
            Find.LetterStack.ReceiveLetter("Void.ProjectDefencePactTitle".Translate(), "Void.ProjectDefencePactText".Translate(), LetterDefOf.NeutralEvent);
        }

        public static void ActivateFrenemyProtocol()
        {
            Current.Game.GetComponent<VoidGameComp>().frenemyProtocolTicks = Find.TickManager.TicksGame + (GenDate.TicksPerDay * 3);
            Find.LetterStack.ReceiveLetter("Void.ProjectFrenemyTitle".Translate(), "Void.ProjectFrenemyText".Translate(), LetterDefOf.NeutralEvent);
        }

        public static Site MakeSite(WorldObjectDef worldObjectDef, SitePartDef sitePartDef, int tile, Faction faction, bool ifHostileThenMustRemainHostile = true)
        {
            var site = (Site)WorldObjectMaker.MakeWorldObject(worldObjectDef);
            site.Tile = tile;
            site.SetFaction(faction);
            if (ifHostileThenMustRemainHostile && faction != null && faction.HostileTo(Faction.OfPlayer))
            {
                site.factionMustRemainHostile = true;
            }
            site.AddPart(new SitePart(site, sitePartDef, SitePartDefOf.PossibleUnknownThreatMarker.Worker.GenerateDefaultParams(0f, tile, faction)));
            site.desiredThreatPoints = site.ActualThreatPoints;
            return site;
        }
    }
}
