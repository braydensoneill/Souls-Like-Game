using System;

namespace BON
{
    public static class AttackAnimationRules
    {
        // Leave the first event beyond the entry blend plus a source-frame safety
        // margin. A short clip must never hit while its pose is still blending in.
        public static float TrimStartSeconds(float fraction, float length, float firstEvent,
            float frameRate, float blendSeconds, float windupSpeed)
        {
            float requested = Math.Max(0f, Math.Min(0.2f, fraction)) * Math.Max(0f, length);
            return ClampStartSeconds(requested, firstEvent, frameRate, blendSeconds, windupSpeed);
        }

        public static float ClampStartSeconds(float requested, float firstEvent,
            float frameRate, float blendSeconds, float windupSpeed)
        {
            float margin = Math.Max(0f, blendSeconds) * Math.Max(0.1f, windupSpeed)
                + 1f / Math.Max(1f, frameRate);
            return Math.Min(Math.Max(0f, requested), Math.Max(0f, firstEvent - margin));
        }
    }
}