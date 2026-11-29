using System.Collections.Generic;
using Verse;

namespace VoidEvents
{
    public class CompProperties_SwallowedItems : CompProperties
    {
        public int maxSwallowedItems;
        public CompProperties_SwallowedItems()
        {
            compClass = typeof(CompSwallowedItems);
        }
    }
    public class CompSwallowedItems : ThingComp, IThingHolder
    {
        public ThingOwner innerContainer;
        public CompSwallowedItems()
        {
            innerContainer = new ThingOwner<Thing>(this);
        }
        public CompProperties_SwallowedItems Props => base.props as CompProperties_SwallowedItems;
        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        public ThingOwner GetDirectlyHeldThings()
        {
            return innerContainer;
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            if (previousMap != null)
            {
                ReleaseSwallowedItems(previousMap);
            }
        }
        public void ReleaseSwallowedItems(Map map)
        {
            // TryDrop removes the item from the container only when it was placed, so nothing is lost
            // if the map is full or the spot is blocked (the old code removed first and ignored the result).
            for (int i = innerContainer.Count - 1; i >= 0; i--)
            {
                innerContainer.TryDrop(innerContainer[i], parent.Position, map, ThingPlaceMode.Near, out _);
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
        }
    }
}
