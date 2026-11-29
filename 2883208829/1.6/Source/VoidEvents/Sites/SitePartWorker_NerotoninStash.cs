using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using System.Collections.Generic;
using Verse;
using Verse.AI.Group;
using Verse.Grammar;

namespace VoidEvents
{
	public class SitePartWorker_NerotoninStash : SitePartWorker
	{
		public override void Notify_GeneratedByQuestGen(SitePart part, Slate slate, List<Rule> outExtraDescriptionRules, Dictionary<string, string> outExtraDescriptionConstants)
		{
			base.Notify_GeneratedByQuestGen(part, slate, outExtraDescriptionRules, outExtraDescriptionConstants);
			var amount = Rand.RangeInclusive(10, 50);
			List<Thing> list = new List<Thing>();
			var nerotonin = ThingMaker.MakeThing(VoidDefOf.RH_Nerotonin8B);
			nerotonin.stackCount = amount;
			list.Add(nerotonin);
			part.things = new ThingOwner<Thing>(part, oneStackOnly: false);
			part.things.TryAddRangeOrTransfer(list, canMergeWithExistingStacks: false);
			slate.Set("generatedItemStashThings", list);
			outExtraDescriptionRules.Add(new Rule_String("itemStashContents", GenLabel.ThingsLabel(list)));
			outExtraDescriptionRules.Add(new Rule_String("itemStashContentsValue", GenThing.GetMarketValue(list).ToStringMoney()));
		}

		public override string GetPostProcessedThreatLabel(Site site, SitePart sitePart)
		{
			string text = base.GetPostProcessedThreatLabel(site, sitePart);
			if (site.HasWorldObjectTimeout)
			{
				text += " (" + "DurationLeft".Translate(site.WorldObjectTimeoutTicksLeft.ToStringTicksToPeriod()) + ")";
			}
			return text;
		}

        public override void SitePartWorkerTick(SitePart sitePart)
        {
            base.SitePartWorkerTick(sitePart);
            Map map = sitePart.site.Map;
            if (map == null || Find.TickManager.TicksGame % 250 != 0)
            {
                return;
            }
            var gameComp = Current.Game.GetComponent<VoidGameComp>();
            if (gameComp.voidReinforcementsToSend.ContainsKey(map))
            {
                return;
            }
            // Once the defenders have left their first stage (they have noticed the colonists) reinforcements are called.
            var lords = map.lordManager.lords;
            for (int i = 0; i < lords.Count; i++)
            {
                Lord lord = lords[i];
                if (lord.LordJob is LordJob_DefendBase && lord.faction.HostileTo(Faction.OfPlayer)
                    && lord.Graph.lordToils.IndexOf(lord.CurLordToil) >= 2)
                {
                    gameComp.voidReinforcementsToSend[map] = Find.TickManager.TicksAbs + new IntRange(GenDate.TicksPerHour, 3 * GenDate.TicksPerHour).RandomInRange;
                    return;
                }
            }
        }
    }
}
