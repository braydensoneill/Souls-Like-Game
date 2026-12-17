using System.Collections.Generic;
using UnityEngine;

namespace BON.Editor
{
    internal static class PlayerGaits
    {
        enum Pace { Rest, Walk, Run, Sprint, Sneak, Squat }
        const float Tau = 2f * Mathf.PI;

        public static bool Author(MotionDraft d)
        {
            switch (d.Name)
            {
                case "Idle": return Bake(d, Pace.Rest, Vector2.zero, relaxed: true);
                case "OH_Idle_01": return Bake(d, Pace.Rest, Vector2.zero);
                case "TH_Idle_01": return Bake(d, Pace.Rest, Vector2.zero, true);
                case "Crouch_Idle_Humanoid": return Bake(d, Pace.Squat, Vector2.zero);
                case "Sprint Forward": return Bake(d, Pace.Sprint, Vector2.up);
                case "Core_TH_Sprint_F_01_rootM": return Bake(d, Pace.Sprint, Vector2.up, true);
                case "Walk Forward": return Bake(d, Pace.Walk, Vector2.up, relaxed: true);
                case "Run Forward": return Bake(d, Pace.Run, Vector2.up, relaxed: true);
                case "Crouch_Walk_Forward_Humanoid": return Bake(d, Pace.Sneak, Vector2.up);
                case "Crouch_Walk_Backward": return Bake(d, Pace.Sneak, Vector2.down);
                case "Crouch_Strafe_Left_Humanoid": return Bake(d, Pace.Sneak, Vector2.left);
                case "Crouch_Strafe_Right_Humanoid": return Bake(d, Pace.Sneak, Vector2.right);
            }

            string[] parts = d.Name.Split('_');
            if (parts.Length != 6 || parts[0] != "Core" || (parts[1] != "OH" && parts[1] != "TH") ||
                (parts[2] != "Walk" && parts[2] != "Run") || parts[4] != "01" || parts[5] != "rootM")
                return false;

            Vector2 direction;
            switch (parts[3])
            {
                case "F": direction = Vector2.up; break;
                case "FR": direction = new Vector2(1, 1); break;
                case "R": direction = Vector2.right; break;
                case "BR": direction = new Vector2(1, -1); break;
                case "B": direction = Vector2.down; break;
                case "BL": direction = new Vector2(-1, -1); break;
                case "L": direction = Vector2.left; break;
                case "FL": direction = new Vector2(-1, 1); break;
                default: return false;
            }
            return Bake(d, parts[2] == "Walk" ? Pace.Walk : Pace.Run, direction.normalized, parts[1] == "TH");
        }

        // Distances are fractions of hip-to-ankle length. Support is the fraction
        // of one full left-to-left cycle spent on the ground by each foot.
        readonly struct Rhythm
        {
            public readonly float Support, Reach, Lift, Height, Sink, Drive, Lean;

            public Rhythm(float support, float reach, float lift, float height, float sink, float drive, float lean)
            {
                Support = support;
                Reach = reach;
                Lift = lift;
                Height = height;
                Sink = sink;
                Drive = drive;
                Lean = lean;
            }
        }

        static Rhythm Score(Pace pace)
        {
            switch (pace)
            {
                case Pace.Walk:   return new Rhythm(.59f, .29f, .105f, .932f, .037f, .52f, .19f);
                case Pace.Run:    return new Rhythm(.39f, .35f, .31f, .917f, .086f, .86f, .27f);
                case Pace.Sprint: return new Rhythm(.32f, .39f, .44f, .898f, .107f, 1.1f, .38f);
                case Pace.Sneak:  return new Rhythm(.64f, .22f, .088f, .718f, .043f, .38f, .43f);
                case Pace.Squat:  return new Rhythm(1f, 0f, 0f, .704f, .012f, .13f, .42f);
                default:          return new Rhythm(1f, 0f, 0f, .909f, .009f, .16f, .17f);
            }
        }

        static float Cycle(float t) => t - Mathf.Floor(t);
        static float Wave(float t) => Mathf.Cos(Tau * t);

        // Both feet see the same pelvis height. Walking rises over the supporting
        // foot; running absorbs weight at mid-support and rebounds into flight.
        static float Load(Rhythm r, float t)
        {
            if (r.Reach == 0f) return .5f + .5f * Wave(t - .09f);
            float bottom = r.Support > .5f ? .075f : .43f * r.Support;
            float weight = .5f + .5f * Wave(2f * (t - bottom));
            return weight * (.72f + .28f * weight);
        }

        readonly struct Step
        {
            public readonly float Hip, Out, Knee, Ankle, Roll, Air, Travel;

            public Step(Rhythm r, Vector2 dir, float time, float side)
            {
                // side +1 is left. The two lanes widen on lateral travel so the
                // closing foot can gather underneath without crossing the leader.
                float t = Cycle(time + (side < 0f ? .5f : 0f));
                float lateral = Mathf.Abs(dir.x);
                float back = Mathf.Max(0f, -dir.y);
                float reach = r.Reach * (1f - .40f * lateral - .18f * back);
                float swing = Mathf.InverseLerp(r.Support, 1f, t);
                float pass = swing * swing * (3f - 2f * swing);
                // Constant retreat under the body during support. The cubic
                // return matches that same velocity at lift-off and touchdown.
                Travel = r.Reach == 0f ? 0f : 1f + 2f * (pass - t) / r.Support;
                float arc = Mathf.Sin(Mathf.PI * swing);
                Air = arc * arc;
                float lift = r.Lift * Air * (1f - .43f * lateral - .33f * back)
                    * (1f + .24f * Mathf.Sin(Tau * swing) * dir.y);
                float low = r.Height < .8f ? 1f : 0f;
                // Standing weight shifts belong in the rib cage, not the foot lanes.
                float shift = r.Reach == 0f ? 0f : .022f * Wave(time - .19f);
                float width = .074f + .056f * low + .102f * lateral;
                float outward = width - side * (dir.x * reach * Travel + shift) + .027f * Air;
                float stagger = r.Reach == 0f ? .096f : .018f + .046f * lateral;
                float forward = dir.y * reach * Travel + side * stagger + .088f * low;
                float down = r.Height - r.Sink * (r.Reach == 0f ? .5f : Load(r, time)) - lift;

                // Equal thigh/shin triangle: shorten the effective leg on pickup,
                // not on the planted pass. Reserve flexion even at full extension.
                float vertical = Mathf.Sqrt(down * down + outward * outward);
                float length = Mathf.Sqrt(vertical * vertical + forward * forward);
                float bend = Mathf.Acos(Mathf.Min(.986f, length)) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(forward, vertical) * Mathf.Rad2Deg;
                float spread = Mathf.Atan2(outward, down) * Mathf.Rad2Deg;
                Hip = .77f - (pitch + bend) / 47f - .18f * low;
                Out = .04f + spread / 63f + low * (.32f + side * .23f);
                Knee = 1.13f - 2f * bend / 72f;
                // Follow the shin on support, let the toe trail on pickup, then
                // bring it through before the next landing. Reverse for retreat.
                Roll = Air * (1f - 2f * swing) * dir.y;
                Ankle = Mathf.Clamp(-.19f + (pitch - bend + 20f) / 66f - .48f * Roll - .14f * Air, -.85f, .55f);
            }
        }

        // A folded knee puts peak thigh advance before ankle contact. Locate
        // the landmark on our own trajectory, not on a source muscle curve.
        static float Landmark(Rhythm r, Vector2 dir)
        {
            float best = float.NegativeInfinity, phase = 0f;
            for (int i = 0; i < 512; i++)
            {
                float t = i / 512f;
                var left = new Step(r, dir, t, 1f);
                float lead = dir.y == 0f ? -dir.x * left.Out : -dir.y * left.Hip;
                if (lead <= best) continue;
                best = lead;
                phase = t;
            }
            return phase;
        }

        static bool Bake(MotionDraft d, Pace pace, Vector2 dir, bool paired = false, bool relaxed = false)
        {
            Rhythm r = Score(pace);
            bool still = r.Reach == 0f;
            float start = still ? 0f : Landmark(r, dir) - d.Phase;
            int count = 2 * Mathf.Clamp(Mathf.CeilToInt(d.Length * 30f), 32, 120);
            var curves = new Dictionary<string, float[]>();
            for (int i = 0; i < count; i++)
            {
                void Key(string muscle, float value)
                {
                    if (!curves.TryGetValue(muscle, out var keys))
                        curves[muscle] = keys = new float[count + 1];
                    keys[i] = value;
                }

                float t = Cycle(start + (float)i / count);
                float drive = r.Drive;
                float breath = .78f * Wave(t - .33f) + .22f * Wave(2f * t - .53f);
                float weight = Load(r, t) - .5f;
                float lag = Load(r, t - .045f) - .5f;
                float sway = drive * Wave(t - (still ? 0f : .19f));
                float lean = r.Lean * (still ? .78f : .32f + .14f * dir.y);
                float bias = relaxed ? .024f : .083f;
                float stride = still ? 1f : dir.y + .46f * dir.x;
                float hips = drive * stride * Wave(t + .055f);
                float shoulders = -drive * stride * Wave(t + .005f);
                float inhale = (still ? .048f : .015f) * breath;

                // Pelvis yaw is carried by the preserved root. Express the split
                // through the thigh twists, lumbar spine and delayed rib cage.
                Key("Spine Front-Back", -lean - .13f * drive * weight + .4f * inhale);
                Key("Spine Left-Right", .125f * sway - .077f * dir.x);
                Key("Spine Twist Left-Right", bias * .44f - .112f * hips);
                Key("Chest Front-Back", -.24f * lean - .092f * drive * lag + inhale);
                Key("Chest Left-Right", -.083f * sway + .024f * dir.x);
                Key("Chest Twist Left-Right", bias + .145f * shoulders);
                Key("UpperChest Front-Back", .12f * lean + .48f * inhale - .042f * drive * lag);
                Key("UpperChest Left-Right", -.032f * sway + .012f * breath);
                Key("UpperChest Twist Left-Right", .054f * shoulders + .011f * breath);
                Key("Neck Nod Down-Up", .45f * lean + .068f * drive * lag - .46f * inhale);
                Key("Neck Tilt Left-Right", -.036f * sway + .028f * dir.x);
                Key("Neck Turn Left-Right", -.62f * bias - .108f * shoulders + .045f * dir.x);
                Key("Head Nod Down-Up", .34f * lean + .049f * drive * weight - .32f * inhale);
                Key("Head Tilt Left-Right", .019f * dir.x - .021f * sway + .007f * breath);
                Key("Head Turn Left-Right", -.41f * bias + .078f * hips + .017f * breath);

                void Limb(string side, float sign)
                {
                    var leg = new Step(r, dir, t, sign);
                    Key(side + " Upper Leg Front-Back", leg.Hip);
                    Key(side + " Upper Leg In-Out", leg.Out);
                    Key(side + " Upper Leg Twist In-Out", .055f + .066f * sign * hips + .08f * leg.Out);
                    Key(side + " Lower Leg Stretch", leg.Knee);
                    Key(side + " Lower Leg Twist In-Out", .026f - .039f * sign * hips - .032f * leg.Air);
                    Key(side + " Foot Up-Down", leg.Ankle);
                    Key(side + " Foot Twist In-Out", .043f - .045f * sign * hips + .023f * leg.Out);
                    Key(side + " Toes Up-Down", .046f * leg.Travel * dir.y - .21f * leg.Roll + .018f * weight);
                    if (paired) return;

                    // The lead arm opens for balance. The other elbow stays nearer
                    // the ribs. Forearms follow the shoulder rather than reversing
                    // simultaneously with it, and the wrists settle last.
                    float open = sign > 0f ? 1f : 0f;
                    float reach = sign * shoulders * (relaxed ? 1f : .83f + .12f * open);
                    float follow = -sign * drive * stride * Wave(t - .056f);
                    float gather = sign * sway * dir.x;
                    float guard = relaxed ? .035f : .115f;
                    Key(side + " Shoulder Down-Up", -.165f + .66f * inhale - .079f * drive * lag + .026f * reach);
                    Key(side + " Shoulder Front-Back", .046f + .15f * reach + .024f * sign * breath);
                    Key(side + " Arm Down-Up", -.73f + .061f * open + .081f * drive + .069f * reach * reach + .094f * gather - .025f * lag);
                    Key(side + " Arm Front-Back", -guard - .056f * sign - .385f * reach + .049f * gather + .34f * inhale);
                    Key(side + " Arm Twist In-Out", -.102f + .047f * sign - .106f * reach + .024f * breath);
                    Key(side + " Forearm Stretch", .392f - guard - .047f * open - .468f * drive - .184f * follow + .042f * lag);
                    Key(side + " Forearm Twist In-Out", -.119f + .062f * sign + .078f * follow - .28f * inhale);
                    Key(side + " Hand Down-Up", -.072f + .059f * follow + .032f * drive * weight);
                    Key(side + " Hand In-Out", .043f * sign - .046f * reach + .015f * breath);
                }

                Limb("Left", 1f);
                Limb("Right", -1f);
            }

            foreach (var curve in curves)
            {
                curve.Value[count] = curve.Value[0];
                d.Set(curve.Key, curve.Value);
            }
            if (paired) d.ContactArms();
            return true;
        }
    }
}