using System;

namespace BON
{
    public static class ChargeAnimationRules
    {
        public const string HeavyAttackName = "OH_Heavy_Attack_01";
        public const string PreviewSourceAttackName = "OH_Sword_Light_Attack_Right_01";
        public const string PreviewClipName = "Light Attack Charge Preview";
        // Use the light slash's drawn-back pose, before its first hit at .333s.
        // Even the readiness pulse stays before the light attack's safe entry trim.
        public const float ReadyPoseSeconds = 0.18f;

        public static float Progress(float heldSeconds, float threshold)
        {
            if (threshold <= 0f) return 0f;
            float onset = Math.Min(0.08f, threshold * 0.2f);
            float t = Math.Max(0f, Math.Min(1f, (heldSeconds - onset) / (threshold - onset)));
            return t * t * (3f - 2f * t);
        }

        public static float PoseSeconds(float heldSeconds, float threshold)
        {
            float pose = 0.04f + (ReadyPoseSeconds - 0.04f) * Progress(heldSeconds, threshold);
            float readyAge = heldSeconds - threshold;
            // A single small tension/settle cue, not repeated shaking or a looping swing.
            if (threshold > 0f && readyAge > 0f && readyAge < 0.12f)
                pose += 0.01f * (float)Math.Sin(Math.PI * readyAge / 0.12f);
            return pose;
        }
    }
}