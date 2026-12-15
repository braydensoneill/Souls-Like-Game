using System;
using BON;

public static class CombatInputRulesTests
{
    public static void Main()
    {
        var cases = new[]
        {
            (HandEquipment.OneHanded, HandEquipment.Empty, BlockingHand.Right),
            (HandEquipment.Empty, HandEquipment.OneHanded, BlockingHand.Left),
            (HandEquipment.OneHanded, HandEquipment.Shield, BlockingHand.Left),
            (HandEquipment.Shield, HandEquipment.OneHanded, BlockingHand.Right),
            (HandEquipment.OneHanded, HandEquipment.OneHanded, BlockingHand.Both),
            (HandEquipment.Empty, HandEquipment.Empty, BlockingHand.Both),
            (HandEquipment.TwoHanded, HandEquipment.Empty, BlockingHand.TwoHanded),
            (HandEquipment.Empty, HandEquipment.TwoHanded, BlockingHand.TwoHanded),
            (HandEquipment.Bow, HandEquipment.Empty, BlockingHand.Right),
            (HandEquipment.Empty, HandEquipment.Bow, BlockingHand.Left),
            (HandEquipment.Shield, HandEquipment.Shield, BlockingHand.Both),
            (HandEquipment.Shield, HandEquipment.Empty, BlockingHand.Right),
            (HandEquipment.Empty, HandEquipment.Shield, BlockingHand.Left)
        };
        int count = 0;
        foreach (var c in cases)
        {
            var actual = CombatInputRules.ResolveBlock(c.Item1, c.Item2, true);
            if (actual != c.Item3) throw new Exception($"Case {count}: expected {c.Item3}, got {actual}");
            count++;
        }
        // Release must drop guarding for every possible equipment pairing.
        foreach (HandEquipment right in Enum.GetValues(typeof(HandEquipment)))
        foreach (HandEquipment left in Enum.GetValues(typeof(HandEquipment)))
        {
            bool dual = right == HandEquipment.OneHanded && left == HandEquipment.OneHanded;
            Check(CombatInputRules.IsDualWielding(right, left) == dual, $"Wrong style: {right}/{left}");
            if (CombatInputRules.ResolveBlock(right, left, false) != BlockingHand.None)
                throw new Exception($"Release left a guard active: {right}/{left}");
            count++;
        }
        Console.WriteLine($"PASS: {count} combat-input routing cases (production implementation).");
        var attacks = new[]
        {
            (HandEquipment.OneHanded, HandEquipment.Empty, AttackHand.Right),
            (HandEquipment.Empty, HandEquipment.OneHanded, AttackHand.Left),
            (HandEquipment.OneHanded, HandEquipment.OneHanded, AttackHand.Right),
            (HandEquipment.Shield, HandEquipment.OneHanded, AttackHand.Left),
            (HandEquipment.OneHanded, HandEquipment.Shield, AttackHand.Right),
            (HandEquipment.TwoHanded, HandEquipment.Empty, AttackHand.Right),
            (HandEquipment.Empty, HandEquipment.Bow, AttackHand.Left),
            (HandEquipment.Empty, HandEquipment.Shield, AttackHand.Left),
            (HandEquipment.Shield, HandEquipment.Empty, AttackHand.Right),
            (HandEquipment.Shield, HandEquipment.Shield, AttackHand.Right),
            (HandEquipment.Empty, HandEquipment.Empty, AttackHand.Right)
        };
        foreach (var attack in attacks)
            Check(CombatInputRules.ResolveAttackHand(attack.Item1, attack.Item2) == attack.Item3, "Primary attack selected the wrong hand.");
        Console.WriteLine("PASS: 11 hand-independent primary attack cases.");
        TestEquipmentTransitions();
        TestEquipmentSelection();
        TestJumpAnimationSelection();
        TestStandingJumpPose();
        TestAdaptiveJumpArms();
        TestAttackTrimming();
        TestChargePresentation();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void TestEquipmentTransitions()
    {
        var sword = new ArmEquipmentTransition();
        var shield = new ArmEquipmentTransition();
        sword.Reset(true);
        shield.Reset(true);
        // Running -> hold shield: protection takes priority, the other arm draws normally.
        shield.Request(false, true);
        Check(!shield.IsSheathed && !shield.IsPlaying, "Blocking hand must draw immediately.");
        Check(sword.Request(false, false) == EquipmentTransitionRequest.Start, "Sword arm should animate independently.");
        sword.Advance(0.49f, 0.5f);
        Check(sword.IsSheathed && sword.IsPlaying, "Sword must remain on body until contact.");
        sword.Advance(0.5f, 0.5f);
        Check(!sword.IsSheathed && sword.IsPlaying, "Draw must transfer at contact, then finish its reach.");
        sword.Advance(1f, 0.5f);
        Check(!sword.IsPlaying, "Draw must finish.");
        Check(sword.Request(false, false) == EquipmentTransitionRequest.None, "Held draw must not restart.");

        sword.Request(true, false);
        sword.Advance(0.49f, 0.5f);
        Check(!sword.IsSheathed, "Sheath must keep sword in hand before contact.");
        sword.Advance(0.5f, 0.5f);
        Check(sword.IsSheathed, "Sheath must transfer at contact.");
        sword.Request(false, true);
        Check(!sword.IsSheathed && !sword.IsPlaying, "Attack after sheath contact must draw immediately.");
        sword.Advance(1f, 0.5f);
        Check(!sword.IsSheathed, "Canceled animation must not perform a late transfer.");

        sword.Request(true, true);
        Check(!sword.IsSheathed && !sword.IsPlaying, "Timer expiration must not sheath during an action.");
        Check(sword.Request(true, false) == EquipmentTransitionRequest.Start, "Deferred sheath must resume when free.");
        Check(sword.Request(false, false) == EquipmentTransitionRequest.Cancel, "Reverse before contact cancels redundant reach.");
        sword.Reset(true);
        sword.Request(false, false);
        sword.Advance(0.6f, 0.5f);
        Check(sword.Request(true, false) == EquipmentTransitionRequest.Start, "Reverse after contact requires a new reach.");
        sword.Advance(1.4f, 0.5f);
        Check(sword.IsSheathed && !sword.IsPlaying, "Low frame rate must still complete the transfer.");
        sword.Reset(false);
        Check(!sword.IsPlaying && !sword.IsSheathed, "Equipment swap/reset clears pending transfer.");
        sword.Request(true, false);
        sword.Advance(0.2f, 0.5f);
        for (int frame = 0; frame < 120; frame++)
        {
            sword.Request(true, true);
            Check(!sword.IsPlaying && !sword.IsSheathed, "Guard start/hold/end must continuously defer sheathing.");
        }
        Check(sword.Request(true, false) == EquipmentTransitionRequest.Start, "Sheath resumes once guard is fully gone.");
        Console.WriteLine("PASS: per-arm transitions, interruptions and 120-frame guard ownership sequence.");
    }

    private static void TestEquipmentSelection()
    {
        var cases = new[]
        {
            ("sword", "shield", "axe", false, false, false, "axe", "shield"),
            ("sword", "shield", "axe", true, false, false, "sword", "axe"),
            ("sword", "shield", "shield", false, false, false, "shield", "empty"),
            ("sword", "shield", "sword", true, false, false, "empty", "sword"),
            ("claymore", "empty", "shield", true, false, true, "empty", "shield"),
            ("sword", "shield", "claymore", false, true, false, "claymore", "empty"),
            ("sword", "shield", "claymore", true, true, false, "claymore", "empty"),
            ("empty", "empty", "staff", true, false, false, "empty", "staff"),
            ("empty", "shield", "sword", false, false, false, "sword", "shield")
        };
        foreach (var c in cases)
        {
            EquipmentSelectionRules.Resolve(c.Item1, c.Item2, "empty", c.Item3, c.Item4, c.Item5, c.Item6,
                out string main, out string off);
            Check(main == c.Item7 && off == c.Item8, $"Equipment selection failed for {c.Item3}.");
        }
        Console.WriteLine($"PASS: {cases.Length} main/off-hand equipment selection cases.");
    }

    private static void TestJumpAnimationSelection()
    {
        Check(!JumpAnimationRules.UseSprintJump(false, 0f, 7f), "Standing jump must use the new clip.");
        Check(!JumpAnimationRules.UseSprintJump(false, 1f, 7f), "Walking jump must use the new clip.");
        Check(!JumpAnimationRules.UseSprintJump(false, 5f, 7f), "Running jump must use the new clip.");
        Check(!JumpAnimationRules.UseSprintJump(true, 0f, 7f), "Holding sprint at rest must not pick the sprint clip.");
        Check(!JumpAnimationRules.UseSprintJump(true, 5f, 7f), "Must reach sprint speed before picking sprint animation.");
        Check(JumpAnimationRules.UseSprintJump(true, 7f, 7f), "Actual sprint must keep the existing jump.");
        Check(JumpAnimationRules.UseSprintJump(true, 6.999f, 7f), "Velocity rounding must not change the sprint style.");
        Check(!JumpAnimationRules.UseSprintJump(false, 7f, 7f), "Aiming/exhausted state must not count as sprinting.");
        Check(JumpAnimationRules.UseSprintJump(true, 9f, 9f), "Custom sprint speed must be respected.");
        Check(!JumpAnimationRules.UseSprintJump(true, 7f, 9f), "Do not hardcode the default sprint speed.");
        Console.WriteLine("PASS: 10 jump-animation selection cases.");
    }

    private static void TestAdaptiveJumpArms()
    {
        Check(JumpAnimationRules.JumpArmIntensity(1f, 0.5f) == 0f, "Ordinary hops must use lowered arms.");
        Check(JumpAnimationRules.JumpArmIntensity(4f, 0.5f) == 1f, "Large drops must allow the full balance pose.");
        Check(JumpAnimationRules.JumpArmIntensity(1f, 1.4f) == 1f, "Long airtime must allow the full pose.");
        Check(JumpAnimationRules.JumpArmIntensity(30f, 8f) == 1f, "No nearby ground must stay bounded.");
        Check(JumpAnimationRules.JumpArmIntensity(-1f, -1f) == 0f, "Invalid negative extents must not amplify arms.");
        float previous = 0f;
        for (int i = 0; i <= 100; i++)
        {
            float intensity = JumpAnimationRules.JumpArmIntensity(1f + 3f * i / 100f, 0.5f);
            Check(intensity >= previous && intensity <= 1f, "Height interpolation must be monotonic and bounded.");
            Check(intensity - previous < 0.02f, "Height interpolation must not have a threshold pop.");
            previous = intensity;
        }
        Check(JumpAnimationRules.RemainingFlightTime(-8f, 0f, 32f) == 0f, "Touchdown has no remaining fall time.");
        Check(Math.Abs(JumpAnimationRules.RemainingFlightTime(8f, 0f, 32f) - 0.5f) < 0.0001f, "Launch prediction must include ascent and descent.");
        for (int frame = 0; frame <= 50; frame++)
        {
            float t = frame / 100f;
            float height = Math.Max(0f, 8f * t - 16f * t * t);
            float velocity = 8f - 32f * t;
            float expectedTime = t + JumpAnimationRules.RemainingFlightTime(velocity, height, 32f);
            Check(Math.Abs(expectedTime - 0.5f) < 0.0001f, "Prediction must stay stable along a normal ballistic jump.");
        }
        Check(JumpAnimationRules.RemainingFlightTime(-8f, 10f, 32f) > JumpAnimationRules.RemainingFlightTime(-8f, 1f, 32f),
            "Lower ground must increase predicted airtime.");
        Console.WriteLine("PASS: adaptive jump-arm height/time blending and ballistic flight prediction.");
    }

    private static void TestChargePresentation()
    {
        Check(ChargeAnimationRules.Progress(.05f, .65f) == 0f, "Quick taps must not flash a charge pose.");
        Check(ChargeAnimationRules.Progress(.65f, .65f) == 1f, "Readiness must match the weapon threshold.");
        Check(ChargeAnimationRules.Progress(5f, .65f) == 1f, "Holding after ready must stay bounded.");
        Check(ChargeAnimationRules.Progress(1f, 0f) == 0f, "Instant-heavy weapons have no charging phase.");
        float previous = 0f;
        for (int i = 0; i <= 65; i++)
        {
            float progress = ChargeAnimationRules.Progress(i / 100f, .65f);
            Check(progress >= previous && progress <= 1f, "Charge buildup must be monotonic.");
            previous = progress;
        }
        float ready = ChargeAnimationRules.ReadyPoseSeconds;
        Check(Math.Abs(ChargeAnimationRules.PoseSeconds(.65f, .65f) - ready) < .00001f, "Threshold must reach the ready pose.");
        Check(ChargeAnimationRules.PoseSeconds(.71f, .65f) > ready, "Readiness should give one small settling cue.");
        Check(Math.Abs(ChargeAnimationRules.PoseSeconds(3f, .65f) - ready) < .00001f, "Ready must settle, not repeatedly shake.");
        Check(ChargeAnimationRules.PoseSeconds(.71f, .65f) < .33333334f, "Light charge pose stays before the first light-hit event.");
        float lightEntry = AttackAnimationRules.TrimStartSeconds(.15f, 1.4333333f, .33333334f, 30f, .07f, 1.5f);
        Check(ChargeAnimationRules.PoseSeconds(.71f, .65f) <= lightEntry, "Readiness pulse must not pass the light attack's safe release entry.");
        float start = AttackAnimationRules.ClampStartSeconds(.49f, .5f, 60f, .07f, 1.5f);
        Check((.5f - start) / 1.5f >= .07f, "Prepared charge release must still protect the entry blend and first hit.");
        Console.WriteLine("PASS: charge anticipation, tap suppression, exact threshold, settling cue and safe release.");
    }

    private static void TestAttackTrimming()
    {
        // Actual clip lengths and first events for OH1, OH2, heavy, TH1 and TH2.
        float[] lengths = { 1.4333333f, 1.5333334f, 1.5f, 1.8666668f, 2.0333335f };
        float[] events = { 0.33333334f, 0.33333334f, 0.5f, 0.5f, 0.43333334f };
        float[] sampleRates = { 30f, 30f, 60f, 30f, 30f };
        for (int i = 0; i < lengths.Length; i++)
        {
            float trim = AttackAnimationRules.TrimStartSeconds(0.15f, lengths[i], events[i], sampleRates[i], 0.07f, 1.5f);
            float hitDelay = (events[i] - trim) / 1.5f;
            Check(trim > 0 && trim < events[i], "Trim must remove dead wind-up without skipping any event.");
            Check(hitDelay >= 0.07f && hitDelay < 0.19f, "Hit must land after blend-in and stay responsive.");
        }
        Check(AttackAnimationRules.TrimStartSeconds(1f, 1f, 0f, 60f, .07f, 1.5f) == 0f, "An event at clip start forbids trimming.");
        Check(AttackAnimationRules.TrimStartSeconds(-1f, 1f, .5f, 60f, .07f, 1.5f) == 0f, "Negative trim must clamp to zero.");
        Check(AttackAnimationRules.TrimStartSeconds(1f, 1f, .8f, 60f, 0f, 1f) == .2f, "Trim fraction must remain bounded.");
        Check(AttackAnimationRules.TrimStartSeconds(.2f, 1f, .1f, 0f, .07f, 1.5f) == 0f, "Missing sample rate must be conservative and finite.");
        Console.WriteLine("PASS: event-safe attack trimming, entry-blend margin and responsive hit timing.");
    }

    private static void TestStandingJumpPose()
    {
        foreach (float velocity in new[] { 8f, 4f, 0f, -4f, -8f })
        foreach (float proximity in new[] { 0f, .5f, 1f })
            Check(JumpAnimationRules.StandingPose(8f, velocity, proximity, true) ==
                JumpAnimationRules.StandingPose(8f, velocity, proximity, false),
                "Running and idle jumps must sample the same hop pose throughout flight.");
        Check(JumpAnimationRules.LandingPose(.9f, .08f, .16f, true) ==
            JumpAnimationRules.LandingPose(.9f, .08f, .16f, false), "Running and idle landing timing must match.");
        Check(!JumpAnimationRules.UseRunningJump(0f, 1f), "Idle uses the upright hop.");
        Check(!JumpAnimationRules.UseRunningJump(1f, 1f), "Walking uses the upright hop.");
        Check(JumpAnimationRules.UseRunningJump(5f, 1f), "Running retains its route while sharing the idle animation.");
        Check(JumpAnimationRules.StandingPose(8f, 0f, 0f, true) == JumpAnimationRules.StandingApex, "Running apex uses the idle clip landmark.");
        Check(Math.Abs(JumpAnimationRules.StandingPose(8f, -8f, 0f, true) - JumpAnimationRules.StandingContact) < 1e-7f, "Running contact uses the idle clip landmark.");
        Check(JumpAnimationRules.LandingPose(JumpAnimationRules.RunningContact, 1f, 0.16f, true) == 1f,
            "Running landing must finish the shared hop's settling frames.");
        Check(JumpAnimationRules.StandingPose(8f, 8f, 0f) == 0f, "Launch must begin at trimmed takeoff, not a crouch.");
        Check(JumpAnimationRules.StandingPose(8f, 0f, 0f) == JumpAnimationRules.StandingApex, "Physics apex must match clip apex.");
        Check(Math.Abs(JumpAnimationRules.StandingPose(8f, -8f, 0f) - JumpAnimationRules.StandingContact) < 1e-7f, "Descent must reach contact pose.");
        Check(JumpAnimationRules.StandingPose(8f, 4f, 1f) < JumpAnimationRules.StandingApex, "Ground ray must not force landing while rising.");
        float distant = JumpAnimationRules.StandingPose(8f, -2f, 0f);
        float near = JumpAnimationRules.StandingPose(8f, -2f, 0.5f);
        float contact = JumpAnimationRules.StandingPose(8f, -2f, 1f);
        Check(distant < near && near < contact, "Leg extension must follow gradual ground approach.");
        Check(JumpAnimationRules.StandingPose(8f, -2f, 0.001f) - distant < 0.0001f,
            "First ground detection must not force the contact pose.");
        Check(JumpAnimationRules.LandingPose(0.8f, 0f, 0.16f) == 0.8f, "Touchdown must start at the current pose.");
        Check(JumpAnimationRules.LandingPose(0.8f, 0.16f, 0.16f) == 1f, "Settling must finish at clip end.");
        Check(JumpAnimationRules.LandingPose(0.8f, 1f, 0.16f) == 1f, "Settling must not overshoot.");
        Check(JumpAnimationRules.AdvanceStandingPose(0.7f, 0.2f, 0.02f) == 0.7f, "Velocity jitter must not rewind the pose.");
        Check(JumpAnimationRules.AdvanceStandingPose(0.4f, 0.9f, 0.02f) <= 0.50001f, "Ground anticipation must not snap legs straight.");
        Check(JumpAnimationRules.AdvanceStandingPose(0.4f, 0.9f, 0f) == 0.4f, "Pause must not advance the pose.");
        foreach (int fps in new[] { 30, 50, 60, 120 })
        {
            float pose = 0f;
            for (int frame = 0; frame <= fps; frame++)
            {
                float velocity = 8f - 16f * frame / fps;
                float proximity = Math.Max(0f, (frame / (float)fps - 0.75f) / 0.25f);
                float target = JumpAnimationRules.StandingPose(8f, velocity, proximity);
                float next = JumpAnimationRules.AdvanceStandingPose(pose, target, 1f / fps);
                Check(next >= pose && next <= JumpAnimationRules.StandingContact, "Pose must stay monotonic and bounded.");
                pose = next;
            }
            // Render smoothing may trail contact by less than one fifth of a source
            // frame. The unlocked landing follow-through then reaches the exact end.
            Check(Math.Abs(pose - JumpAnimationRules.StandingContact) < 0.2f / 36f,
                "Contact smoothing must not visibly lag behind touchdown.");
            Check(JumpAnimationRules.LandingPose(pose, 0.16f, 0.16f) == 1f,
                "Landing must settle completely at every tested update rate.");
        }
        Console.WriteLine("PASS: standing-jump landmarks, no rewind, no contact snap, and 30/50/60/120 Hz progression.");
        CrouchGaitTests();
    }

    private static void CrouchGaitTests()
    {
        const int F = CrouchGaitRules.Forward, R = CrouchGaitRules.Right, B = CrouchGaitRules.Backward, L = CrouchGaitRules.Left, N = CrouchGaitRules.None;
        // Fresh starts pick the nearest gait; exact (keyboard) diagonals prefer forward/backward.
        var fresh = new[] { (0f, F), (90f, R), (180f, B), (-90f, L), (-180f, B), (30f, F), (60f, R),
            (45f, F), (-45f, F), (135f, B), (-135f, B), (44f, F), (46f, R), (-46f, L), (134f, R), (136f, B) };
        foreach (var c in fresh)
            Check(CrouchGaitRules.Choose(c.Item1, N, 10f) == c.Item2, $"Fresh heading {c.Item1} should pick gait {c.Item2}.");
        // Hysteresis: hold the current gait up to 45 + 10 degrees, then switch to the nearest.
        Check(CrouchGaitRules.Choose(45f, R, 10f) == R, "Strafing right then adding forward keeps the strafe.");
        Check(CrouchGaitRules.Choose(54f, F, 10f) == F, "Within hysteresis the gait must not flicker.");
        Check(CrouchGaitRules.Choose(56f, F, 10f) == R, "Beyond hysteresis the nearest gait takes over.");
        Check(CrouchGaitRules.Choose(-170f, F, 10f) == B, "Reversing picks the backward gait.");
        // The twist always turns the chosen gait onto the heading, never more than 45 + hysteresis.
        for (float heading = -180f; heading <= 180f; heading += 7.5f)
        for (int current = N; current <= L; current++)
        {
            int gait = CrouchGaitRules.Choose(heading, current, 10f);
            float twist = CrouchGaitRules.Twist(heading, gait);
            Check(Math.Abs(twist) <= 55.001f, $"Twist {twist} too large at heading {heading} from gait {current}.");
            Check(Math.Abs(CrouchGaitRules.DeltaAngle(CrouchGaitRules.GaitAngle(gait) + twist, heading)) < 0.001f,
                "Gait plus twist must equal the heading.");
        }
        // Playback keeps the planted foot in step with movement; idle plays at normal speed.
        Check(Math.Abs(CrouchGaitRules.PlaybackSpeed(1.5f, 1f, 1.25f) - 1.2f) < 0.0001f, "Full input must match speed.");
        Check(CrouchGaitRules.PlaybackSpeed(0f, 0f, 1.25f) == 1f, "Idle must play at normal speed.");
        Check(Math.Abs(CrouchGaitRules.PlaybackSpeed(0.75f, 0.5f, 1f) - 1.25f) < 0.0001f, "Partial input eases toward the matched rate.");
        Check(CrouchGaitRules.PlaybackSpeed(1.5f, 1f, 0f) == 1f, "Invalid authored speed must not divide by zero.");
        Check(CrouchGaitRules.UpperStride(0f, 0f) == 0f, "Still crouch keeps the idle torso.");
        Check(CrouchGaitRules.UpperStride(0f, 1f) == 1f, "Pure strafe uses forward torso motion.");
        Check(CrouchGaitRules.UpperStride(-.02f, .5f) == .5f, "Stick drift must not reverse a side step.");
        Check(CrouchGaitRules.UpperStride(-.4f, .6f) == -.6f, "Back diagonals use backward torso motion.");
        Check(CrouchGaitRules.UpperStride(.4f, .6f) == .6f, "Forward diagonals preserve stride intensity.");
        Console.WriteLine("PASS: crouch gait selection, upper stride, hysteresis, leg twist and speed matching.");
    }
}