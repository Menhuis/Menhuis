using RimWorld.BaseGen;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace VoidEvents
{
    public class VoidCamp : Site
	{
        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
        {
            var comp = this.GetComponent<VoidReinforcements>();
            if (comp.planetKillerIsDestroyed)
            {
                return base.ShouldRemoveMapNow(out alsoRemoveWorldObject);
            }
            else
            {
                alsoRemoveWorldObject = false;
                return false;
            }
        }

        public override void Destroy()
        {
            base.Destroy();
            var gameCond = Find.World.GameConditionManager.GetActiveCondition(VoidDefOf2.Void_PlanetKiller);
            if (gameCond is GameCondition_VoidPlanetkiller planetKiller)
            {
                planetKiller.EndNoImpact(makeVoidDefeated: false);
            }
        }
    }
}
