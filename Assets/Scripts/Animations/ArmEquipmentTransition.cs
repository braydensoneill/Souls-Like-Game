namespace BON
{
    public enum EquipmentTransitionRequest { None, Start, Cancel }

    // Presentation only: never locks input, grants protection or enables a hitbox.
    public sealed class ArmEquipmentTransition
    {
        public bool IsSheathed { get; private set; }
        public bool TargetSheathed { get; private set; }
        public bool IsPlaying { get; private set; }

        public void Reset(bool sheathed)
        {
            IsSheathed = TargetSheathed = sheathed;
            IsPlaying = false;
        }

        public EquipmentTransitionRequest Request(bool sheathed, bool actionOwnsArm)
        {
            if (actionOwnsArm)
            {
                bool wasPlaying = IsPlaying;
                IsPlaying = false;
                TargetSheathed = sheathed;
                // Drawing cannot delay an action; sheathing must wait until the arm is free.
                if (!sheathed) IsSheathed = false;
                return wasPlaying ? EquipmentTransitionRequest.Cancel : EquipmentTransitionRequest.None;
            }

            if (IsPlaying && TargetSheathed == sheathed) return EquipmentTransitionRequest.None;
            bool interrupted = IsPlaying;
            IsPlaying = false;
            TargetSheathed = sheathed;
            if (IsSheathed == sheathed)
                return interrupted ? EquipmentTransitionRequest.Cancel : EquipmentTransitionRequest.None;
            IsPlaying = true;
            return EquipmentTransitionRequest.Start;
        }

        public void Advance(float normalizedTime, float transferTime)
        {
            if (!IsPlaying) return;
            if (normalizedTime >= transferTime) IsSheathed = TargetSheathed;
            if (normalizedTime >= 1f)
            {
                IsSheathed = TargetSheathed;
                IsPlaying = false;
            }
        }
    }
}