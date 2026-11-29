using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsekaiLeveling.Effects
{
    /// <summary>
    /// Rendered VFX for the Aura Pressure impulse — an expanding shockwave that reads as
    /// raw presence slamming outward from the caster.
    ///
    /// Layers, all additive (MoteGlow) so they bloom over the terrain:
    ///   1. a hard ground flash at the epicentre
    ///   2. three staggered shockwave RINGS racing out to the ability's real radius
    ///   3. a vertical pressure column erupting from the caster
    ///   4. radial ground streaks fired outward
    ///   5. a camera shake scaled to the radius
    ///
    /// Textures are procedural (no art dependency) and materials are cached per
    /// (texture, colour, quantised alpha) so a burst allocates nothing per frame.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class AuraPressureFX
    {
        // North-south foreshortening for anything lying flat on the ground — matches the
        // value AuraSystem uses so both read as the same perspective plane.
        private const float GROUND_PERSPECTIVE = 0.55f;
        private const float LIFETIME = 1.15f;   // seconds the whole burst lasts

        private static readonly Texture2D RingTex;
        private static readonly Texture2D BeamTex;
        private static readonly Texture2D StreakTex;

        private static readonly Dictionary<Texture, Dictionary<Color, Material>> MatCache
            = new Dictionary<Texture, Dictionary<Color, Material>>();

        static AuraPressureFX()
        {
            RingTex = GenerateRingTexture(256);
            BeamTex = GenerateBeamTexture(64, 256);
            StreakTex = GenerateStreakTexture(128, 32);
        }

        // ───────────────────────── Public entry point ─────────────────────────

        /// <summary>Fires the impulse VFX at a position. Safe to call with a null map.</summary>
        public static void Trigger(Map map, Vector3 pos, float radius, Color color)
        {
            if (map == null) return;
            map.GetComponent<AuraPressureFxManager>()?.Add(pos, radius, color);

            // A real shove of pressure — scaled by reach, capped so SSS doesn't nauseate.
            try
            {
                if (map == Find.CurrentMap)
                    Find.CameraDriver?.shaker?.DoShake(Mathf.Min(0.6f, 0.12f + radius * 0.012f));
            }
            catch { /* camera not ready — cosmetic only */ }
        }

        // ───────────────────────── Drawing ─────────────────────────

        internal static void Draw(Vector3 pos, float startTime, float radius, Color color, float time)
        {
            float age = time - startTime;
            if (age < 0f || age > LIFETIME) return;

            Color accent = Color.Lerp(color, Color.white, 0.55f);
            float groundY = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.04f;

            // Higher ranks reach further AND hit heavier at the epicentre, so the flash and
            // column grow with the radius instead of staying a fixed size at every rank.
            float mag = Mathf.Clamp(radius / 12f, 1f, 2.2f);

            DrawEpicentreFlash(pos, groundY, accent, age, mag);
            DrawShockwaveRings(pos, groundY, radius, color, accent, age);
            DrawPressureColumn(pos, groundY, color, accent, age, mag);
            DrawRadialStreaks(pos, groundY, radius, accent, age);
        }

        /// <summary>Hard bloom at the caster's feet — sells the moment of release.</summary>
        private static void DrawEpicentreFlash(Vector3 pos, float y, Color accent, float age, float mag)
        {
            const float life = 0.32f;
            if (age > life) return;
            float t = age / life;
            float size = Mathf.Lerp(2.5f, 9f, t * t) * mag;
            float alpha = (1f - t) * 0.95f;

            Vector3 p = new Vector3(pos.x, y + 0.02f, pos.z);
            Material mat = GetMat(AuraSystemGlowTexture(), accent, alpha);
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(p, Quaternion.identity, new Vector3(size, 1f, size * GROUND_PERSPECTIVE)),
                mat, 0);
        }

        /// <summary>Three staggered rings racing out to the ability's true radius.</summary>
        private static void DrawShockwaveRings(Vector3 pos, float y, float radius,
                                               Color color, Color accent, float age)
        {
            const float ringLife = 0.8f;
            for (int i = 0; i < 3; i++)
            {
                float delay = i * 0.11f;
                float t = (age - delay) / ringLife;
                if (t < 0f || t > 1f) continue;

                // Fast out of the gate, easing as it loses energy.
                float ease = 1f - (1f - t) * (1f - t);
                float r = Mathf.Lerp(radius * 0.18f, radius * 1.04f, ease);
                float alpha = (1f - t) * (i == 0 ? 0.85f : 0.5f);
                Color c = i == 0 ? accent : color;

                Vector3 p = new Vector3(pos.x, y + 0.01f * i, pos.z);
                Graphics.DrawMesh(MeshPool.plane10,
                    Matrix4x4.TRS(p, Quaternion.identity,
                        new Vector3(r * 2f, 1f, r * 2f * GROUND_PERSPECTIVE)),
                    GetMat(RingTex, c, alpha), 0);
            }
        }

        /// <summary>
        /// Vertical column of force at the caster. Height goes on the VISIBLE Z axis —
        /// RimWorld's top-down camera cannot see the Y axis at all.
        /// </summary>
        private static void DrawPressureColumn(Vector3 pos, float y, Color color, Color accent, float age, float mag)
        {
            const float life = 0.6f;
            if (age > life) return;
            float t = age / life;

            float h = Mathf.Lerp(1.2f, 7.5f, Mathf.Sqrt(t)) * mag;
            float w = Mathf.Lerp(2.6f, 1.1f, t) * mag;
            float alpha = (1f - t) * 0.8f;

            Vector3 p = new Vector3(pos.x, y + 0.05f, pos.z + h * 0.35f);
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(p, Quaternion.identity, new Vector3(w, 1f, h)),
                GetMat(BeamTex, color, alpha), 0);

            // Brighter inner core
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(p, Quaternion.identity, new Vector3(w * 0.4f, 1f, h * 0.92f)),
                GetMat(BeamTex, accent, alpha * 1.1f), 0);
        }

        /// <summary>Streaks fired outward along the ground, like cracks of force.</summary>
        private static void DrawRadialStreaks(Vector3 pos, float y, float radius, Color accent, float age)
        {
            const float life = 0.55f;
            if (age > life) return;
            float t = age / life;
            float ease = 1f - (1f - t) * (1f - t);
            float alpha = (1f - t) * 0.75f;

            const int count = 14;
            float dist = Mathf.Lerp(radius * 0.15f, radius * 0.85f, ease);
            float len = Mathf.Lerp(1.2f, 3.2f, t) * Mathf.Clamp(radius / 12f, 0.6f, 2.4f);
            float wid = Mathf.Lerp(0.7f, 0.22f, t);

            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * 360f;
                float rad = ang * Mathf.Deg2Rad;
                float x = Mathf.Cos(rad) * dist;
                float z = Mathf.Sin(rad) * dist * GROUND_PERSPECTIVE;

                Vector3 p = new Vector3(pos.x + x, y + 0.03f, pos.z + z);
                Matrix4x4 m =
                    Matrix4x4.Translate(p)
                    * Matrix4x4.Scale(new Vector3(1f, 1f, GROUND_PERSPECTIVE))
                    * Matrix4x4.Rotate(Quaternion.Euler(0f, -ang, 0f))
                    * Matrix4x4.Scale(new Vector3(len, 1f, wid));
                Graphics.DrawMesh(MeshPool.plane10, m, GetMat(StreakTex, accent, alpha), 0);
            }
        }

        // ───────────────────────── Materials ─────────────────────────

        private static Material GetMat(Texture tex, Color color, float alpha)
        {
            if (alpha < 0f) alpha = 0f;
            else if (alpha > 1f) alpha = 1f;
            float q = Mathf.Round(alpha * 20f) / 20f;         // quantise so the cache stays bounded
            Color key = new Color(color.r, color.g, color.b, q);

            if (!MatCache.TryGetValue(tex, out var cache))
            {
                cache = new Dictionary<Color, Material>();
                MatCache[tex] = cache;
            }
            if (!cache.TryGetValue(key, out Material mat) || mat == null)
            {
                mat = new Material(ShaderDatabase.MoteGlow) { mainTexture = tex, color = key };
                cache[key] = mat;
            }
            return mat;
        }

        /// <summary>Reuses AuraSystem's soft radial glow for the epicentre flash.</summary>
        private static Texture _glowTex;
        private static Texture AuraSystemGlowTexture()
        {
            if (_glowTex == null)
                _glowTex = AuraSystem.GetGlowMaterial(Color.white, 1f).mainTexture;
            return _glowTex;
        }

        public static void ClearCaches()
        {
            foreach (var c in MatCache.Values) c.Clear();
            MatCache.Clear();
            _glowTex = null;
        }

        // ───────────────────────── Procedural textures ─────────────────────────

        /// <summary>Annulus with soft inner and outer falloff — the shockwave ring.</summary>
        private static Texture2D GenerateRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            const float ringPos = 0.82f;    // where the band sits, 0..1 of the radius
            const float ringWidth = 0.16f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f;
                    if (d <= 1f)
                    {
                        float band = Mathf.Abs(d - ringPos) / ringWidth;
                        if (band < 1f)
                        {
                            a = 1f - band;
                            a = a * a;                       // soft shoulders
                            a *= Mathf.Clamp01((1f - d) * 6f); // never clip at the quad edge
                        }
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        /// <summary>Vertical shaft: bright core, soft sides, fading toward the top.</summary>
        private static Texture2D GenerateBeamTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            float cx = w * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float vy = (float)y / (h - 1);                    // 0 bottom, 1 top
                float vfade = vy < 0.10f
                    ? vy / 0.10f
                    : Mathf.Pow(1f - (vy - 0.10f) / 0.90f, 1.5f);
                for (int x = 0; x < w; x++)
                {
                    float hx = Mathf.Abs((x - cx) / cx);
                    float hfade = hx < 1f ? (1f - hx) : 0f;
                    hfade *= hfade;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, hfade * vfade));
                }
            }
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        /// <summary>Tapered dash — bright at the leading edge, trailing off behind.</summary>
        private static Texture2D GenerateStreakTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            float cy = h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / (w - 1);                    // 0 tail, 1 head
                float along = Mathf.Pow(nx, 1.6f);                // energy piles at the head
                float halfH = Mathf.Lerp(0.12f, 0.5f, nx) * h;
                for (int y = 0; y < h; y++)
                {
                    float dy = Mathf.Abs(y - cy);
                    float a = 0f;
                    if (dy < halfH && halfH > 0.001f)
                    {
                        float edge = 1f - dy / halfH;
                        a = edge * edge * along;
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }
    }

    /// <summary>
    /// Holds and renders the active Aura Pressure bursts on a map. Auto-added to every map.
    /// Drawing happens in MapComponentUpdate because world-space meshes only render during
    /// the map's Update pass, not during OnGUI.
    /// </summary>
    public class AuraPressureFxManager : MapComponent
    {
        private struct Impulse
        {
            public Vector3 pos;
            public float start;
            public float radius;
            public Color color;
        }

        private readonly List<Impulse> active = new List<Impulse>();

        public AuraPressureFxManager(Map map) : base(map) { }

        public void Add(Vector3 pos, float radius, Color color)
        {
            // Bursts are short and rare; this is just a runaway guard.
            if (active.Count > 12) active.RemoveAt(0);
            active.Add(new Impulse
            {
                pos = pos,
                start = Time.time,
                radius = Mathf.Max(1f, radius),
                color = color,
            });
        }

        public override void MapComponentUpdate()
        {
            if (active.Count == 0) return;
            if (map != Find.CurrentMap) { active.Clear(); return; }

            float now = Time.time;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Impulse imp = active[i];
                if (now - imp.start > 1.2f) { active.RemoveAt(i); continue; }
                AuraPressureFX.Draw(imp.pos, imp.start, imp.radius, imp.color, now);
            }
        }
    }
}
