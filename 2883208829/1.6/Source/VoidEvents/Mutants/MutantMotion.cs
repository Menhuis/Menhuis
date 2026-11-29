using UnityEngine;
using Verse;

namespace VoidEvents
{
    /// <summary>One frame of body deformation: where the body is drawn relative to where it is, how it is tilted and squashed.</summary>
    public struct MutantPose
    {
        public Vector3 offset;
        public float angle;
        public Vector3 scale;

        public static MutantPose Neutral => new MutantPose { offset = Vector3.zero, angle = 0f, scale = new Vector3(1f, 1f, 1f) };
    }

    /// <summary>
    /// Works out how a monster's body is deformed while it walks, stands or twitches.
    /// Pure function of the monster, its settings and the tick, so it is safe to call from the render threads.
    /// </summary>
    public static class MutantMotion
    {
        private const float TwoPi = Mathf.PI * 2f;
        private const int TwitchBlock = 40;

        public static MutantPose Evaluate(Mutant m, MutantVisuals v, int ticks)
        {
            float size = m.bodyWidth;
            int seed = m.thingIDNumber;
            float moving = m.moveBlend;
            float idle = 1f - moving;
            float agg = m.aggro;
            // A monster that has a target shakes harder: everything that trembles is scaled by this.
            float rage = 1f + agg * v.frenzy;

            // Stop-motion: the pose only changes every few ticks.
            int t = v.stutterTicks > 1 ? ticks / v.stutterTicks * v.stutterTicks : ticks;

            float sp = (m.gaitSteps + m.movePct) * v.stride;
            if (v.frames > 0)
            {
                sp = Mathf.Floor(sp * v.frames) / v.frames;
            }
            float idx = Mathf.Floor(sp);
            float u = sp - idx;
            bool even = (((int)idx) & 1) == 0;
            float side = even ? 1f : -1f;
            // Every step is a little different, so the walk never settles into a rhythm.
            float vary = 0.75f + 0.5f * Hash(seed + 17, (int)idx);
            float weight = Mathf.Clamp((even ? 1f + v.limp : 1f - v.limp) * vary, 0.1f, 2.2f);
            float arc = Mathf.Sin(Mathf.PI * u);
            float lag = Mathf.Pow(u, Mathf.Max(0.2f, v.snap)) - u;
            float foot = Mathf.Exp(-7f * u);
            float jit = v.jitter * (1f + 0.5f * agg * v.frenzy);

            float fwd = v.lurch * lag * vary + v.lean * (1f + agg);
            float lat = v.sway * side * arc * weight;
            float up = v.bob * arc * weight;
            float ang = v.roll * side * arc * weight;
            float sx = 1f;
            float sz = 1f;

            switch (v.gait)
            {
                case MutantGait.Heave:
                    up = -v.bob * foot * weight;
                    sx += v.squash * foot;
                    sz -= v.squash * foot;
                    break;

                case MutantGait.Skitter:
                    up = 0f;
                    lat += jit * Smooth(seed, t, 2);
                    fwd += jit * Smooth(seed + 1, t, 2);
                    ang += jit * 100f * Smooth(seed + 2, t, 3);
                    break;

                case MutantGait.Glitch:
                    ang += jit * 100f * (Hash(seed + 3, t / 2) * 2f - 1f);
                    break;

                case MutantGait.Pendulum:
                {
                    float swing = Mathf.Sin(Mathf.PI * sp);
                    ang = v.roll * swing * weight;
                    lat = v.sway * Mathf.Cos(Mathf.PI * sp) * weight;
                    up = v.bob * Mathf.Abs(swing);
                    break;
                }

                case MutantGait.Coil:
                {
                    if (u < 0.3f)
                    {
                        float c = Mathf.Sin(Mathf.PI * 0.5f * (u / 0.3f));
                        up = -v.bob * 0.35f * c;
                        sz -= v.squash * c;
                        sx += v.squash * 0.5f * c;
                        ang = 0f;
                    }
                    else
                    {
                        float a = Mathf.Sin(Mathf.PI * ((u - 0.3f) / 0.7f));
                        up = v.bob * a;
                        sz += v.squash * 0.6f * a;
                        sx -= v.squash * 0.3f * a;
                        ang = v.roll * side * a;
                    }
                    break;
                }

                case MutantGait.Prowl:
                {
                    float bound = Mathf.Abs(Mathf.Sin(TwoPi * 0.5f * sp * 2f));
                    up = v.bob * bound;
                    sz += v.squash * (bound - 0.5f);
                    sx -= v.squash * 0.5f * (bound - 0.5f);
                    break;
                }

                case MutantGait.Wallow:
                {
                    float pulse = Mathf.Sin(Mathf.PI * sp);
                    sx += v.squash * pulse;
                    sz -= v.squash * 0.6f * pulse;
                    up = -v.bob * foot;
                    break;
                }

                case MutantGait.Rattle:
                    lat += jit * (Hash(seed + 4, t) * 2f - 1f);
                    up += jit * 0.6f * (Hash(seed + 5, t) * 2f - 1f);
                    ang += jit * 100f * (Hash(seed + 6, t) * 2f - 1f);
                    break;

                case MutantGait.Convulse:
                {
                    float spasm = Smooth(seed + 7, t, 5);
                    ang += jit * 100f * spasm;
                    lat += jit * Smooth(seed + 8, t, 4);
                    sx += v.squash * Mathf.Abs(spasm);
                    break;
                }
            }

            // Stumbles: now and then a step goes wrong, the body pitches forward and catches itself.
            if (v.stumble > 0f && moving > 0.3f && Hash(seed + 21, (int)idx) < v.stumble)
            {
                float s = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.25f));
                up -= 0.05f * s;
                fwd += 0.11f * s;
                ang += side * 16f * s;
                sx += 0.05f * s;
                sz -= 0.04f * s;
            }

            // Standing: breathing, shudder.
            float breath = v.breathe * Mathf.Sin(ticks * 0.045f + (seed & 7));
            sx += breath;
            sz += breath * 0.6f;
            float shudder = idle * v.idleShudder * rage * Smooth(seed + 9, t, 3);

            // Twitches happen whether the monster is moving or not.
            float twX = 0f, twZ = 0f, twA = 0f;
            if (v.twitch > 0f)
            {
                Twitch(seed, ticks, v.twitch * rage, out float strength, out float dirAngle);
                if (strength > 0f)
                {
                    twX = Mathf.Cos(dirAngle) * v.twitchSize * strength;
                    twZ = Mathf.Sin(dirAngle) * v.twitchSize * strength;
                    twA = v.twitchAngle * strength * (Hash(seed + 11, (int)(dirAngle * 100f)) < 0.5f ? 1f : -1f);
                }
            }

            float dx = m.dirX, dz = m.dirZ;
            float px = -dz, pz = dx;

            float ox = (dx * fwd + px * lat) * moving + twX;
            float oz = (dz * fwd + pz * lat + up) * moving + twZ;
            float oa = ang * moving + shudder + twA;

            // Keep the walk believable.
            float limit = 0.3f;
            ox = Mathf.Clamp(ox, -limit, limit);
            oz = Mathf.Clamp(oz, -limit, limit);
            oa = Mathf.Clamp(oa, -25f, 25f);

            // ---- events on top of the walk. These may go further than the walk is allowed to. ----

            // A fit: the whole body is thrown about at random for half a second.
            if (v.seizure > 0f)
            {
                const int block = 150;
                int b = ticks / block;
                if (Hash(seed ^ 0x2B, b) < v.seizure * block / 3600f)
                {
                    int start = (int)(Hash(seed ^ 0x2C, b) * 100f);
                    int len = 10 + (int)(Hash(seed ^ 0x2D, b) * 16f);
                    int local = ticks - b * block;
                    if (local >= start && local < start + len)
                    {
                        float env = Mathf.Sin(Mathf.PI * (local - start + 0.5f) / len);
                        ox += (Hash(seed + 41, ticks) * 2f - 1f) * v.seizureSize * env;
                        oz += (Hash(seed + 42, ticks) * 2f - 1f) * v.seizureSize * env;
                        oa += (Hash(seed + 43, ticks) * 2f - 1f) * 22f * env;
                        sx += (Hash(seed + 44, ticks) * 2f - 1f) * 0.08f * env;
                        sz += (Hash(seed + 45, ticks) * 2f - 1f) * 0.08f * env;
                    }
                }
            }

            // Spotting an enemy: the head whips round and the body jerks back before it charges.
            int dn = ticks - m.noticeTick;
            if (dn >= 0 && dn < 22)
            {
                float k = 1f - dn / 22f;
                float whip = Hash(seed + 31, m.noticeTick) < 0.5f ? 1f : -1f;
                oa += whip * v.noticeAngle * k * Mathf.Cos(dn * 0.7f);
                float back = -0.06f * k * k;
                ox += m.dirX * back;
                oz += m.dirZ * back;
                sz += 0.05f * k;
                sx -= 0.04f * k;
            }

            // Striking: thrown at the target, then thrashing as it recoils.
            int ds = ticks - m.strikeTick;
            if (ds >= 0 && ds < 26)
            {
                float reach;
                if (ds < 4)
                {
                    float e = ds / 4f;
                    reach = 1f - (1f - e) * (1f - e);
                }
                else
                {
                    float r = 1f - (ds - 4) / 22f;
                    reach = r * r;
                }
                float thrash = ds >= 3 ? (1f - (ds - 3) / 23f) : 0f;
                float throwDist = v.lunge * reach + v.lunge * 0.3f * thrash * Mathf.Sin(ds * 1.7f);
                ox += m.strikeX * throwDist;
                oz += m.strikeZ * throwDist;
                oa += (Hash(seed + 33, ds) * 2f - 1f) * 15f * thrash;
                sz += 0.12f * reach;
                sx -= 0.06f * reach;
            }

            // Being hit: knocked away and shaken.
            int dh = ticks - m.hitTick;
            if (dh >= 0 && dh < 14)
            {
                float k = 1f - dh / 14f;
                k *= k;
                ox += m.hitX * v.flinch * k;
                oz += m.hitZ * v.flinch * k;
                oa += m.hitSide * v.flinchAngle * k * Mathf.Cos(dh * 1.2f);
                sx += 0.06f * k;
                sz -= 0.05f * k;
            }

            // Spraying: rears back and swells, then heaves forward with every burst.
            if (m.charge > 0f)
            {
                float c = m.charge;
                ox -= m.sprayX * 0.1f * c;
                oz -= m.sprayZ * 0.1f * c;
                sx += 0.12f * c;
                sz += 0.09f * c;
                oa += Smooth(seed + 51, ticks, 2) * 9f * c;
            }
            else if (m.Spewing)
            {
                float beat = Mathf.Sin(ticks * 0.75f);
                ox += m.sprayX * (0.07f + 0.06f * beat);
                oz += m.sprayZ * (0.07f + 0.06f * beat);
                sx += 0.1f + 0.05f * beat;
                sz += 0.08f - 0.04f * beat;
                oa += Smooth(seed + 52, ticks, 2) * 8f;
            }

            // Tone down every squash and stretch for monsters that should look stiffer.
            if (v.squish != 1f)
            {
                sx = 1f + (sx - 1f) * v.squish;
                sz = 1f + (sz - 1f) * v.squish;
            }

            var pose = new MutantPose
            {
                offset = new Vector3(ox * size, 0f, oz * size),
                angle = Mathf.Clamp(oa, -40f, 40f),
                scale = new Vector3(Mathf.Clamp(sx, 0.7f, 1.35f), 1f, Mathf.Clamp(sz, 0.7f, 1.35f))
            };
            return pose;
        }

        /// <summary>Deterministic noise in 0..1.</summary>
        private static float Hash(int a, int b)
        {
            unchecked
            {
                uint x = (uint)(a * 73856093) ^ (uint)(b * 19349663);
                x ^= x >> 13;
                x *= 0x5bd1e995u;
                x ^= x >> 15;
                return (x & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Smooth noise in -1..1 that changes over roughly <paramref name="period"/> ticks.</summary>
        private static float Smooth(int seed, int t, int period)
        {
            float k = t / (float)period;
            int i = (int)Mathf.Floor(k);
            float f = k - i;
            f = f * f * (3f - 2f * f);
            return (Hash(seed, i) + (Hash(seed, i + 1) - Hash(seed, i)) * f) * 2f - 1f;
        }

        /// <summary>A short random jerk. Strength is 0 outside the jerk, up to 1 in the middle of it.</summary>
        private static void Twitch(int seed, int ticks, float perTenSeconds, out float strength, out float dirAngle)
        {
            strength = 0f;
            dirAngle = 0f;
            int block = ticks / TwitchBlock;
            float chance = perTenSeconds * TwitchBlock / 600f;
            if (Hash(seed ^ 0x51, block) >= chance)
            {
                return;
            }
            int start = (int)(Hash(seed ^ 0x77, block) * 28f);
            int len = 3 + (int)(Hash(seed ^ 0x99, block) * 5f);
            int local = ticks - block * TwitchBlock;
            if (local < start || local >= start + len)
            {
                return;
            }
            float x = (local - start + 0.5f) / len;
            strength = 1f - Mathf.Abs(x * 2f - 1f);
            dirAngle = Hash(seed ^ 0x13, block) * TwoPi;
        }
    }

    /// <summary>
    /// Draws a monster's body through <see cref="MutantMotion"/>. Used as the worker of the body node in the
    /// monster render tree, so wounds and everything attached to the body move with it.
    /// </summary>
    public class PawnRenderNodeWorker_MutantBody : PawnRenderNodeWorker_AnimalBody
    {
        private static bool TryGetPose(PawnDrawParms parms, out MutantPose pose)
        {
            pose = MutantPose.Neutral;
            if (!(parms.pawn is Mutant m) || parms.Portrait || parms.pawn.Dead || parms.pawn.Downed || !m.Spawned)
            {
                return false;
            }
            return m.TryGetPose(out pose);
        }

        public override Vector3 OffsetFor(PawnRenderNode node, PawnDrawParms parms, out Vector3 pivot)
        {
            Vector3 offset = base.OffsetFor(node, parms, out pivot);
            if (TryGetPose(parms, out MutantPose pose))
            {
                offset += pose.offset;
            }
            return offset;
        }

        public override Quaternion RotationFor(PawnRenderNode node, PawnDrawParms parms)
        {
            Quaternion rotation = base.RotationFor(node, parms);
            if (TryGetPose(parms, out MutantPose pose) && pose.angle != 0f)
            {
                rotation = rotation * Quaternion.AngleAxis(pose.angle, Vector3.up);
            }
            return rotation;
        }

        public override Vector3 ScaleFor(PawnRenderNode node, PawnDrawParms parms)
        {
            Vector3 scale = base.ScaleFor(node, parms);
            if (TryGetPose(parms, out MutantPose pose))
            {
                scale = new Vector3(scale.x * pose.scale.x, scale.y, scale.z * pose.scale.z);
            }
            return scale;
        }
    }
}
