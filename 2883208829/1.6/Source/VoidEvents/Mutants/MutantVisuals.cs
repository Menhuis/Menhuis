using Verse;

namespace VoidEvents
{
    /// <summary>How a monster moves. Each value is a different kind of broken walk.</summary>
    public enum MutantGait
    {
        Shamble,   // dragging, lurching steps with a limp
        Heave,     // heavy plodding, the whole body drops on each footfall
        Skitter,   // stop-motion bursts with a constant tremor
        Glitch,    // stuttering frames and sudden short displacements
        Pendulum,  // long limbs swinging the body from side to side
        Coil,      // crouch, spring, land
        Prowl,     // low double-bound with head snaps
        Wallow,    // very slow, pulsing, swollen
        Rattle,    // brittle vibration, every step clacks
        Convulse   // spasms on top of a stumbling walk
    }

    /// <summary>
    /// Movement and decay settings for one monster, set in XML so every monster can be tuned on its own.
    /// Distances are fractions of the body width; angles are degrees.
    /// </summary>
    public class MutantVisuals : DefModExtension
    {
        // ---- movement ----
        public MutantGait gait = MutantGait.Shamble;
        /// <summary>Steps per cell travelled.</summary>
        public float stride = 1f;
        public float bob = 0.02f;
        public float sway = 0.02f;
        public float roll = 3f;
        /// <summary>How far the body lags behind and then snaps forward during a step.</summary>
        public float lurch = 0.08f;
        /// <summary>1 = smooth, higher = longer hesitation and a sharper snap.</summary>
        public float snap = 2f;
        /// <summary>0..1, how much longer one side's step is than the other.</summary>
        public float limp;
        /// <summary>Footfall squash and stretch.</summary>
        public float squash;
        /// <summary>
        /// Scales every squash and stretch the body does (footfalls, strikes, hits, fits, breathing): 1 = as set, lower =
        /// stiffer, 0 = a rigid body.
        /// </summary>
        public float squish = 1f;
        /// <summary>If above 0 the walk only changes pose this many times per step (stop-motion).</summary>
        public int frames;
        /// <summary>If above 1 the whole pose only updates every N ticks.</summary>
        public int stutterTicks;
        /// <summary>Twitches per ten seconds, moving or standing.</summary>
        public float twitch;
        public float twitchSize = 0.04f;
        public float twitchAngle = 6f;
        /// <summary>Constant tremor while standing still.</summary>
        public float idleShudder;
        /// <summary>Constant tremor while walking (Skitter, Rattle).</summary>
        public float jitter;
        public float breathe = 0.01f;

        // ---- horror ----
        /// <summary>0..1, chance that any single step is a stumble: the body pitches forward and catches itself.</summary>
        public float stumble;
        /// <summary>Constant forward lean while moving, in body widths. Grows while the monster is in a fight.</summary>
        public float lean;
        /// <summary>Violent fits per minute. A fit throws the whole body about for roughly half a second.</summary>
        public float seizure;
        public float seizureSize = 0.06f;
        /// <summary>How much extra tremor and twitching the monster gets while it has a target (0 = none).</summary>
        public float frenzy = 1f;
        /// <summary>How far the body is thrown forward when it strikes, in body widths.</summary>
        public float lunge = 0.2f;
        /// <summary>How far the body is knocked away when it is hurt, in body widths.</summary>
        public float flinch = 0.08f;
        public float flinchAngle = 12f;
        /// <summary>How hard the body snaps round when it first spots an enemy (degrees).</summary>
        public float noticeAngle = 18f;

        // ---- noise and smoke ----
        /// <summary>Sound played on a footfall, and how many dust puffs the foot kicks up.</summary>
        public string stepSound;
        public int stepDust;
        public float stepDustSize = 1.3f;
        /// <summary>Camera shake added by each footfall (the player's own screen shake setting still applies).</summary>
        public float stepShake;
        /// <summary>Wisps of smoke or spores trailing the body while it moves, puffs per second (0 = none).</summary>
        public float smoke;
        public float smokeSize = 1.5f;
        /// <summary>A low growl now and then while the monster is on the move, and its average gap in seconds.</summary>
        public string growlSound;
        public float growlEvery;
        /// <summary>Played once when the monster first notices an enemy.</summary>
        public string noticeSound;
        /// <summary>Played as a ranged attack winds up (the Mother's acid spray).</summary>
        public string chargeSound;
        /// <summary>Played on a melee strike, and when the monster is badly hurt.</summary>
        public string attackSound;
        public string hurtSound;

        // ---- corpse ----
        /// <summary>Days after death before the corpse starts to rot (it is not butcherable after that).</summary>
        public float rotStartDays = 0.2f;
        /// <summary>Days after death when the rotting corpse dissolves away (it is removed just before it would turn into a skeleton).</summary>
        public float dessicatedDays = 0.7f;
        /// <summary>Unused: monsters no longer leave a skeleton. Kept so existing race settings still load.</summary>
        public float skeletonLingerDays = 1.2f;
        /// <summary>Unused: monsters no longer leave a skeleton. Kept so existing race settings still load.</summary>
        public string skeletonTexPath = "Things/Pawn/Animal/Bear/Dessicated_Bear_east";
        /// <summary>Unused: monsters no longer leave a skeleton. Kept so existing race settings still load.</summary>
        public float skeletonScale = 0.8f;
    }
}
