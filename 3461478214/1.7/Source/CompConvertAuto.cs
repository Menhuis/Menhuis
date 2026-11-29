using RimWorld;
using Verse;

namespace KeepConverting
{
    public class CompConvertAuto : ThingComp
    {
        public Pawn convertTarget;
        public Ideo convertIdeo;

        public override void PostExposeData()
        {
            base.PostExposeData();

            if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (convertTarget != null)
                    Scribe_References.Look(ref convertTarget, "convertTarget");
            }
            else
            {
                Scribe_References.Look(ref convertTarget, "convertTarget");
            }

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (parent is Pawn pawn)
                {
                    this.convertIdeo = pawn.Ideo;

                    if (GameComponent_ConvertWatcher.ShouldRemoveAutoConvertTarget(pawn, convertTarget, false))
                    {
                        convertTarget = null;
                    }
                }
            }
        }
    }
}