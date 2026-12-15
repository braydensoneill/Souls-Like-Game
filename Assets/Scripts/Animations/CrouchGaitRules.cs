namespace BON
{
    // Crouch locomotion has four authored gaits (forward, right, backward, left) whose
    // footfalls can't be phase-aligned: backward is forward reversed, so a strafe can
    // match one or the other, never both. Blending two gaits therefore floats or
    // shuffles the feet. Instead one gait plays at a time and the legs are twisted
    // toward the actual travel direction (the upper body counter-twists).
    public static class CrouchGaitRules
    {
        public const int Forward = 0, Right = 1, Backward = 2, Left = 3, None = -1;

        public static float GaitAngle(int gait) => gait * 90f;

        // Side steps keep a full walking cadence. Ignore minor backward stick drift.
        public static float UpperStride(float forward, float amount) => forward < -.1f * amount ? -amount : amount;

        // Signed smallest difference b - a in degrees, in (-180, 180].
        public static float DeltaAngle(float a, float b)
        {
            float d = (b - a) % 360f;
            if (d > 180f) d -= 360f;
            if (d <= -180f) d += 360f;
            return d;
        }

        // Heading is degrees clockwise from character forward (0 = forward, 90 = right).
        // Keeps the current gait until the twist it needs exceeds 45 + hysteresis, so
        // keyboard diagonals (exactly 45) and stick noise never flicker between gaits.
        // Without a current gait, the nearest wins and exact diagonals prefer forward/
        // backward, whose stride reads best when twisted.
        public static int Choose(float heading, int current, float hysteresis)
        {
            if (current >= Forward && current <= Left &&
                System.Math.Abs(DeltaAngle(GaitAngle(current), heading)) <= 45f + hysteresis)
                return current;
            int best = Forward;
            float bestError = float.MaxValue;
            for (int gait = Forward; gait <= Left; gait++)
            {
                float error = System.Math.Abs(DeltaAngle(GaitAngle(gait), heading));
                // Ties within half a degree go to forward/backward (even gaits).
                if (error < bestError - 0.5f || (System.Math.Abs(error - bestError) <= 0.5f && gait % 2 == 0 && best % 2 == 1))
                {
                    best = gait;
                    bestError = error;
                }
            }
            return best;
        }

        // Leg twist that turns the chosen gait toward the actual heading.
        public static float Twist(float heading, int gait) => DeltaAngle(GaitAngle(gait), heading);

        // Plays the gait exactly fast enough for its planted foot to keep pace with the
        // character, easing to normal speed as input falls to zero (idle breathing).
        public static float PlaybackSpeed(float moveSpeed, float inputAmount, float authoredSpeed)
        {
            float amount = System.Math.Max(0f, System.Math.Min(1f, inputAmount));
            if (amount <= 0f || authoredSpeed <= 0f) return 1f;
            float fullSpeed = moveSpeed / amount;
            float matched = fullSpeed / authoredSpeed;
            return 1f + (matched - 1f) * amount;
        }
    }
}
