using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.UI
{
    /// <summary>
    /// Aura Pressure gizmo. Gizmos draw during OnGUI, but a world-space radius ring only renders
    /// during the map's Update pass — drawing it straight from GizmoOnGUI shows nothing. So on
    /// hover we just record a request, and <see cref="AuraPressureRingMapComponent"/> draws the
    /// ring at render time (next frame).
    /// </summary>
    public class Command_AuraPressure : Command_Action
    {
        public Pawn caster;
        public float range;

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            GizmoResult result = base.GizmoOnGUI(topLeft, maxWidth, parms);

            if (range > 0f && caster != null && caster.Spawned)
            {
                Rect rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
                if (Mouse.IsOver(rect))
                    AuraPressureRingMapComponent.RequestRing(caster, range);
            }

            return result;
        }
    }

    /// <summary>
    /// Draws the Aura Pressure AOE ring (vanilla white) during the render pass, when a gizmo
    /// hover requested it this/last frame. Auto-added to every map by RimWorld.
    /// </summary>
    public class AuraPressureRingMapComponent : MapComponent
    {
        private static Pawn _caster;
        private static float _range;
        private static int _requestFrame = -999;

        public AuraPressureRingMapComponent(Map map) : base(map) { }

        public static void RequestRing(Pawn caster, float range)
        {
            _caster = caster;
            _range = range;
            _requestFrame = Time.frameCount;
        }

        /// <summary>Drops the cached caster so it can't leak across a save load.</summary>
        public static void ClearState()
        {
            _caster = null;
            _range = 0f;
            _requestFrame = -999;
        }

        public override void MapComponentUpdate()
        {
            if (_caster == null || _range <= 0f) return;
            if (Time.frameCount - _requestFrame > 1) return;            // hover ended
            if (map != Find.CurrentMap || _caster.Map != map || !_caster.Spawned) return;
            GenDraw.DrawRadiusRing(_caster.Position, _range);           // 2-arg = vanilla white ring
        }
    }
}
