namespace BON.Editor
{
    internal static class PlayerEquipmentPoses
    {
        const string TwoHand = "TH_Block_Humanoid";
        const string OneHand = "straight_sword_oh_guard_idle_01";
        const string LeftShield = "Block_Shield_Left_Raised";
        const string RightShield = "Block_Shield_Right_Raised";

        public static bool Author(MotionDraft d)
        {
            switch (d.Name)
            {
                case "Block_Shield_Left": Shield(d, true, !d.Loop); break;
                case "Block_Shield_Right": Shield(d, false, !d.Loop); break;
                case LeftShield: Shield(d, true, false); break;
                case RightShield: Shield(d, false, false); break;
                case OneHand: Sword(d, false); break;
                case TwoHand: Sword(d, true); break;
                case "TH_Block_React_Humanoid": Reaction(d, false); break;
                case "straight_sword_oh_guard_block_01": Reaction(d, true); break;
                case "straight_sword_oh_equip_R_01": Reach(d, false, false); break;
                case "straight_sword_oh_equip_L_01": Reach(d, true, false); break;
                case "straight_sword_oh_equip_R_02": Reach(d, false, true); break;
                case "straight_sword_oh_equip_L_02": Reach(d, true, true); break;
                case "straight_sword_th_equip_02": Reach(d, false, true, true); break;
                case "Parry_Parry_Left": Parry(d, true); break;
                case "Parry_Parry_Right": Parry(d, false); break;
                default: return false;
            }
            return true;
        }

        static readonly float[] Hold = { 0f, .24f, .48f, .77f, 1f };
        static readonly float[] Raise = { 0f, .13f, .32f, .46f, .62f, .81f, 1f };
        static readonly float[] Hit = { 0f, .07f, .16f, .25f, .43f, .69f, 1f };
        static readonly float[] Sweep = { 0f, .14f, .25f, .34f, .45f, .69f, 1f };
        static readonly float[] Transfer = { 0f, .16f, .35f, .5f, .62f, .79f, 1f };

        // Drive the loaded leg, trailing leg and gaze from the same weight shift.
        // Only axial channels need a sign change when switching lead sides.
        static void Body(MotionDraft d, bool left, float[] time, float[] load, float[] turn)
        {
            string lead = left ? "Left " : "Right ";
            string trail = left ? "Right " : "Left ";
            float side = left ? -1f : 1f;
            void Track(string muscle, float start, float scale, float[] input)
            {
                var values = new float[time.Length];
                for (int i = 0; i < values.Length; i++) values[i] = start + scale * input[i];
                d.Keys(muscle, time, values);
            }

            Track(lead + "Upper Leg Front-Back", .11f, .12f, load);
            Track(trail + "Upper Leg Front-Back", -.025f, .09f, load);
            Track(lead + "Upper Leg In-Out", .09f, .045f, load);
            Track(trail + "Upper Leg In-Out", .14f, .025f, load);
            Track(lead + "Lower Leg Stretch", .78f, -.25f, load);
            Track(trail + "Lower Leg Stretch", .81f, -.19f, load);
            Track("Spine Front-Back", -.045f, -.15f, load);
            Track("Spine Left-Right", 0f, .075f * side, load);
            Track("Spine Twist Left-Right", 0f, .46f * side, turn);
            Track("Chest Twist Left-Right", 0f, side, turn);
            Track("Neck Nod Down-Up", -.045f, -.11f, load);
            Track("Head Nod Down-Up", .04f, .095f, load);
            Track("Head Turn Left-Right", 0f, -.72f * side, turn);
        }

        static void Balance(MotionDraft d, string arm, float[] time, params float[] open)
        {
            void Track(string muscle, float rest, float travel)
            {
                d.Keys(arm + muscle, time, System.Array.ConvertAll(open, x => rest + travel * x));
            }
            Track(" Shoulder Down-Up", -.09f, .12f);
            Track(" Shoulder Front-Back", .13f, .14f);
            Track(" Arm Down-Up", -.63f, .28f);
            Track(" Arm Front-Back", .18f, -.24f);
            Track(" Arm Twist In-Out", -.1f, .18f);
            Track(" Forearm Stretch", .33f, .2f);
            Track(" Forearm Twist In-Out", .06f, -.13f);
            Track(" Hand Down-Up", -.055f, .09f);
            Track(" Hand In-Out", .035f, -.08f);
        }

        // One static joint configuration. Paired holds travel through the torso
        // so independent breathing curves cannot pull the hands apart.
        static readonly string[] ArmChannels =
        {
            " Shoulder Down-Up", " Shoulder Front-Back", " Arm Down-Up", " Arm Front-Back",
            " Arm Twist In-Out", " Forearm Stretch", " Forearm Twist In-Out", " Hand Down-Up", " Hand In-Out"
        };

        static void HoldArm(MotionDraft d, string arm, string reference)
        {
            foreach (string channel in ArmChannels)
            {
                string muscle = arm + channel;
                float grip = d.Grip(reference, muscle);
                d.Set(muscle, grip, grip);
            }
        }

        static void Breathe(MotionDraft d, bool left, float angle)
        {
            Body(d, left, Hold, new[] { .61f, .56f, .58f, .65f, .61f },
                new[] { angle, angle - .014f, angle - .009f, angle + .012f, angle });
            d.Keys("Chest Front-Back", Hold, -.085f, -.059f, -.067f, -.098f, -.085f);
        }

        static void Sword(MotionDraft d, bool paired)
        {
            Breathe(d, false, paired ? -.105f : -.21f);
            HoldArm(d, "Right", d.Name);
            if (paired) HoldArm(d, "Left", TwoHand);
            else Balance(d, "Left", Hold, .42f, .38f, .41f, .47f, .42f);
        }

        static void Shield(MotionDraft d, bool left, bool raise)
        {
            string arm = left ? "Left" : "Right";
            string free = left ? "Right" : "Left";
            string reference = left ? LeftShield : RightShield;
            if (!raise)
            {
                Breathe(d, left, -.18f);
                HoldArm(d, arm, reference);
                Balance(d, free, Hold, .29f, .32f, .34f, .27f, .29f);
                return;
            }

            Body(d, left, Raise, new[] { .25f, .45f, .73f, .78f, .65f, .58f, .61f },
                new[] { -.05f, -.1f, -.22f, -.25f, -.19f, -.17f, -.18f });
            d.Keys("Chest Front-Back", Raise, -.04f, -.09f, -.16f, -.12f, -.065f, -.08f, -.085f);
            Balance(d, free, Raise, .08f, .17f, .47f, .53f, .35f, .26f, .29f);
            void Lift(string channel, float rest, float gather, float approach, float crest)
            {
                string muscle = arm + channel;
                float g = d.Grip(reference, muscle);
                d.Keys(muscle, Raise, rest, gather, approach, g + crest, g, g - crest * .12f, g);
            }
            Lift(" Shoulder Down-Up", -.08f, .11f, .24f, .045f);
            Lift(" Shoulder Front-Back", .04f, -.16f, -.34f, -.055f);
            Lift(" Arm Down-Up", -.72f, -.59f, -.26f, .065f);
            Lift(" Arm Front-Back", .12f, .16f, .43f, .035f);
            Lift(" Arm Twist In-Out", 0f, -.07f, -.17f, -.035f);
            Lift(" Forearm Stretch", .48f, .35f, -.08f, -.06f);
            Lift(" Forearm Twist In-Out", 0f, .02f, .11f, .02f);
            Lift(" Hand Down-Up", 0f, -.03f, -.095f, -.04f);
            Lift(" Hand In-Out", 0f, .015f, .065f, .035f);
        }

        static void Reaction(MotionDraft d, bool shield)
        {
            // The controller mirrors the left shield reaction. Let the chest
            // give before the knees bottom out, then push back past the hold.
            Body(d, shield, Hit, new[] { .61f, .66f, .92f, 1f, .75f, .55f, .61f },
                shield ? new[] { -.18f, -.13f, -.03f, -.07f, -.24f, -.195f, -.18f }
                       : new[] { -.105f, -.08f, .015f, .04f, -.15f, -.125f, -.105f });
            d.Keys("Chest Front-Back", Hit, -.085f, .045f, shield ? .11f : .19f, .055f, -.15f, -.099f, -.085f);
            if (!shield)
            {
                HoldArm(d, "Left", TwoHand);
                HoldArm(d, "Right", TwoHand);
                d.Keys("Chest Left-Right", Hit, 0f, -.04f, -.115f, -.082f, .046f, .012f, 0f);
                return;
            }

            Balance(d, "Right", Hit, .29f, .32f, .57f, .73f, .39f, .24f, .29f);
            void Yield(string channel, float catchValue, float fold, float lag, float rebound)
            {
                string muscle = "Left " + channel;
                float g = d.Grip(LeftShield, muscle);
                d.Keys(muscle, Hit, g, g + catchValue, g + fold, g + lag, g + rebound, g + rebound * .18f, g);
            }
            Yield("Shoulder Down-Up", .085f, .16f, .08f, -.04f);
            Yield("Shoulder Front-Back", .14f, .29f, .13f, -.09f);
            Yield("Arm Down-Up", .012f, .08f, .045f, -.03f);
            Yield("Arm Front-Back", -.03f, -.13f, -.095f, .055f);
            Yield("Arm Twist In-Out", 0f, .05f, .075f, -.02f);
            Yield("Forearm Stretch", -.015f, -.115f, -.15f, .063f);
            Yield("Forearm Twist In-Out", 0f, -.035f, -.06f, .015f);
            Yield("Hand Down-Up", 0f, .025f, .07f, -.018f);
            Yield("Hand In-Out", 0f, -.015f, -.04f, .01f);
        }

        static void Parry(MotionDraft d, bool left)
        {
            string arm = left ? "Left " : "Right ";
            Body(d, left, Sweep, new[] { .61f, .86f, .75f, .49f, .51f, .7f, .61f },
                new[] { -.18f, -.33f, -.09f, .22f, .32f, -.06f, -.18f });
            d.Keys("Chest Front-Back", Sweep, -.085f, -.19f, -.15f, -.04f, .015f, -.12f, -.085f);
            Balance(d, left ? "Right" : "Left", Sweep, .29f, .46f, .72f, .81f, .57f, .22f, .29f);
            void Arc(string channel, float wind, float drive, float cross, float open, float returnValue)
            {
                string muscle = arm + channel;
                float g = d.Grip(left ? LeftShield : RightShield, muscle);
                d.Keys(muscle, Sweep, g, wind, drive, cross, open, returnValue, g);
            }
            Arc("Shoulder Front-Back", -.17f, -.46f, -.26f, .16f, -.09f);
            Arc("Shoulder Down-Up", .06f, .32f, .24f, .09f, -.02f);
            Arc("Arm Down-Up", -.35f, -.15f, .11f, .16f, -.29f);
            Arc("Arm Front-Back", .52f, .69f, .38f, -.13f, .21f);
            Arc("Arm Twist In-Out", -.26f, -.32f, -.08f, .24f, .07f);
            Arc("Forearm Stretch", -.23f, -.14f, .29f, .49f, -.04f);
            Arc("Forearm Twist In-Out", .09f, .16f, .02f, -.28f, -.08f);
            Arc("Hand Down-Up", -.05f, -.14f, -.08f, .13f, .055f);
            Arc("Hand In-Out", .04f, .1f, .08f, -.16f, -.04f);
        }

        static void Reach(MotionDraft d, bool left, bool back, bool paired = false)
        {
            Body(d, left, Transfer, new[] { .28f, .44f, .62f, .64f, .51f, .35f, .28f },
                back ? new[] { -.04f, .09f, .25f, .27f, .08f, -.14f, -.04f }
                     : new[] { -.04f, -.15f, -.32f, -.35f, -.19f, .08f, -.04f });
            d.Keys("Chest Front-Back", Transfer, -.05f, -.11f, back ? .035f : -.18f,
                back ? .055f : -.19f, -.08f, -.1f, -.05f);
            ReachArm(d, left ? "Left " : "Right ", back, false);
            if (paired) ReachArm(d, "Left ", true, true);
            else Balance(d, left ? "Right" : "Left", Transfer, .08f, .21f, .54f, .61f, .48f, .19f, .08f);
        }

        static void ReachArm(MotionDraft d, string arm, bool back, bool support)
        {
            // The support elbow trails on approach. Both wrists arrive exactly
            // at transfer; the release arcs out instead of retracing the entry.
            void Key(string channel, float rest, float start, float approach, float release, float follow)
            {
                string muscle = arm + channel;
                float g = d.Grip(d.Name, muscle);
                float first = support ? rest + .35f * (start - rest) : start;
                float near = support ? .55f : .79f;
                d.Keys(muscle, Transfer, rest, first, approach + near * (g - approach), g,
                    g + (support ? .18f : .39f) * (release - g), follow, rest);
            }
            Key("Shoulder Down-Up", 0f, back ? .24f : -.13f, back ? .42f : -.21f, .19f, .035f);
            Key("Shoulder Front-Back", 0f, back ? .12f : -.25f, back ? .25f : -.38f, -.36f, -.12f);
            Key("Arm Down-Up", -.72f, back ? -.37f : -.64f, back ? .48f : -.52f, back ? .61f : -.09f, support ? -.49f : -.26f);
            Key("Arm Front-Back", .12f, back ? .025f : .31f, back ? -.12f : .54f, .46f, support ? .42f : .22f);
            Key("Arm Twist In-Out", 0f, back ? .14f : -.16f, back ? .41f : -.32f, .23f, .085f);
            Key("Forearm Stretch", .48f, .29f, back ? -.36f : .13f, .04f, .36f);
            Key("Forearm Twist In-Out", 0f, .045f, back ? .23f : -.24f, -.19f, -.11f);
            Key("Hand Down-Up", 0f, -.035f, -.19f, .13f, .09f);
            Key("Hand In-Out", 0f, .02f, .11f, -.16f, -.065f);
        }
    }
}