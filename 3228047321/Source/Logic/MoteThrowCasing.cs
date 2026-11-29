using UnityEngine;
using Verse;

namespace BloodAnimations
{
    public class MoteThrowCasing : MoteThrown
    {
        public float speedMultiplier;

        public int facing = 1;

        public float horizontal = BloodDefUtility.Range(0f, 1.5f);
        public float horizontalEndBounce = BloodDefUtility.Range(-1.5f, 1.5f);
        public float vertical = 3f;
        public float verticalEndBounce = BloodDefUtility.Range(0f, 2f);

        Vector3 vector = new Vector3(0f, 0f, 0f);

        protected override Vector3 NextExactPosition(float deltaTime)
        {
            vector.x = facing * horizontal * speedMultiplier;
            vector.z = vertical * speedMultiplier;
            vertical -= 0.2f;

            if (base.AgeSecs > 0.8f)
            {
                rotationRate = 0f;
                return exactPosition;
            }
            else if (base.AgeSecs > 0.6f)
            {
                vector.x = horizontalEndBounce * speedMultiplier;
                vector.z = verticalEndBounce * speedMultiplier;
                verticalEndBounce -= 0.2f;
            }

            return exactPosition + vector * deltaTime;
        }
    }
}
