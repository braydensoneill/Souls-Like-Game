namespace BON
{
    public static class JumpAnimationRules
    {
        // A held sprint button alone is not enough (standing, aiming, exhausted, etc.).
        // Small tolerance avoids changing style due to floating-point velocity noise.
        public static bool UseSprintJump(bool sprintRequested, float horizontalSpeed, float sprintSpeed)
        {
            return sprintRequested && sprintSpeed > 0f && horizontalSpeed >= sprintSpeed - 0.05f;
        }

        // Running and idle now share the upright hop and its pose landmarks.
        // These never retime the approved sprint jump.
        public const float StandingApex = 0.4f;
        public const float StandingContact = 0.95f;
        public const float RunningApex = StandingApex;
        public const float RunningContact = StandingContact;
        public const float RunningSettled = 1f;

        public static bool UseRunningJump(float horizontalSpeed, float walkSpeed)
        {
            return horizontalSpeed > System.Math.Max(walkSpeed * 1.5f, 0.1f);
        }

        public static float StandingPose(float launchSpeed, float verticalSpeed, float groundProximity, bool running = false)
        {
            float apex = running ? RunningApex : StandingApex;
            float contact = running ? RunningContact : StandingContact;
            float speed = System.Math.Max(0.01f, launchSpeed);
            if (verticalSpeed >= 0f)
            {
                float ascent = 1f - System.Math.Min(1f, verticalSpeed / speed);
                return apex * ascent;
            }
            float descent = System.Math.Min(1f, -verticalSpeed / speed);
            float pose = apex + (contact - apex) * descent;
            // Ease into the reach as the ground approaches, instead of jumping to the
            // contact pose the instant the look-ahead ray finds a surface.
            float reach = Smooth01(groundProximity);
            return pose + (contact - pose) * reach;
        }

        public static float LandingPose(float contactPose, float elapsed, float duration, bool running = false)
        {
            float blend = Smooth01(elapsed / System.Math.Max(0.01f, duration));
            // Both non-sprint routes finish the same hop's landing frames.
            float end = running ? RunningSettled : 1f;
            return contactPose + (end - contactPose) * blend;
        }

        public static float RemainingFlightTime(float verticalSpeed, float distanceToGround, float gravity)
        {
            double g = System.Math.Max(0.01f, gravity);
            double height = System.Math.Max(0f, distanceToGround);
            double v = verticalSpeed;
            double root = System.Math.Sqrt(v * v + 2.0 * g * height);
            // Rationalized descending form avoids precision loss close to contact.
            return (float)(v < 0.0 ? 2.0 * height / (root - v) : (v + root) / g);
        }

        public static float JumpArmIntensity(float fallHeight, float flightTime)
        {
            // Ordinary ~1m hops keep their arms low. Give the authored raised-arm pose
            // progressively more influence on 1..4m drops or 0.6..1.4 second flights.
            float height = Smooth01((fallHeight - 1f) / 3f);
            float time = Smooth01((flightTime - 0.6f) / 0.8f);
            return System.Math.Max(height, time);
        }

        private static float Smooth01(float value)
        {
            float t = System.Math.Max(0f, System.Math.Min(1f, value));
            return t * t * (3f - 2f * t);
        }

        public static float AdvanceStandingPose(float current, float target, float delta)
        {
            // Don't scrub backwards on collision/velocity jitter, or snap to contact
            // when ground anticipation first becomes true. A short render-time response
            // smooths the 50 Hz physics samples without delaying control or takeoff.
            float dt = System.Math.Max(0f, delta);
            float response = 1f - (float)System.Math.Exp(-dt / 0.025f);
            float eased = current + System.Math.Max(0f, target - current) * response;
            return System.Math.Min(eased, current + dt * 5f);
        }
    }
}