using System;

namespace BON.Editor
{
    internal static class PlayerActions
    {
        // Absolute Humanoid coordinates. Each silhouette includes both support chains.
        readonly struct Arm
        {
            public readonly float Lift, Reach, Stretch, Wrist, Palm, Shrug;
            public Arm(float lift, float reach, float stretch, float wrist, float palm = 0, float shrug = 0)
            {
                Lift = lift; Reach = reach; Stretch = stretch;
                Wrist = wrist; Palm = palm; Shrug = shrug;
            }
        }

        readonly struct Pose
        {
            public readonly float Pitch, Turn, Lean, Nod;
            public readonly Arm Left, Right;
            public readonly (float thigh, float knee) L, R;
            public Pose(float pitch, float turn, float lean, float nod, Arm left, Arm right,
                (float, float) l, (float, float) r)
            {
                Pitch = pitch; Turn = turn; Lean = lean; Nod = nod;
                Left = left; Right = right; L = l; R = r;
            }
        }

        static void Play(MotionDraft d, params (float time, Pose pose)[] beats)
        {
            // Lead with the base and clavicles. Cap each delay by the shorter adjacent
            // interval so a fast reversal cannot reorder keys. Never shift a seam.
            void Track(string name, float phase, Func<Pose, float> read)
            {
                var times = new float[beats.Length];
                var values = new float[beats.Length];
                for (int i = 0; i < beats.Length; i++)
                {
                    float t = beats[i].time;
                    float span = i == 0 || i == beats.Length - 1 ? 0 :
                        Math.Min(.12f / d.Length, Math.Min(t - beats[i - 1].time, beats[i + 1].time - t));
                    times[i] = t + phase * span;
                    values[i] = read(beats[i].pose);
                }
                d.Keys(name, times, values);
            }

            Track("Spine Front-Back", -.18f, p => p.Pitch);
            Track("Spine Left-Right", -.12f, p => p.Lean * .55f);
            Track("Spine Twist Left-Right", -.16f, p => p.Turn * .28f);
            Track("Chest Front-Back", 0, p => p.Pitch * .78f);
            Track("Chest Left-Right", 0, p => p.Lean);
            Track("Chest Twist Left-Right", 0, p => p.Turn);
            Track("Neck Nod Down-Up", .08f, p => p.Nod * .32f);
            Track("Head Nod Down-Up", .18f, p => p.Nod);
            Track("Head Tilt Left-Right", .14f, p => -.48f * p.Lean);
            Track("Head Turn Left-Right", .1f, p => -.58f * p.Turn);

            void Side(string side, Func<Pose, Arm> arm, Func<Pose, (float thigh, float knee)> leg)
            {
                Track(side + " Shoulder Down-Up", -.26f, p => arm(p).Shrug + .16f * (arm(p).Lift + .55f));
                Track(side + " Shoulder Front-Back", -.31f, p => arm(p).Reach * .38f);
                Track(side + " Arm Down-Up", -.09f, p => arm(p).Lift);
                Track(side + " Arm Front-Back", 0, p => -arm(p).Reach);
                Track(side + " Arm Twist In-Out", -.04f, p => arm(p).Palm * .25f);
                Track(side + " Forearm Stretch", 0, p => arm(p).Stretch);
                Track(side + " Forearm Twist In-Out", .12f, p => arm(p).Palm);
                Track(side + " Hand Down-Up", .24f, p => arm(p).Wrist);
                Track(side + " Hand In-Out", .19f, p => -.22f * arm(p).Palm);
                Track(side + " Upper Leg Front-Back", -.2f, p => .54f - 2.05f * leg(p).thigh);
                Track(side + " Upper Leg In-Out", -.15f, p => .12f + .34f * (1 - leg(p).knee));
                Track(side + " Lower Leg Stretch", -.08f, p => leg(p).knee);
                Track(side + " Foot Up-Down", .08f, p => -.19f - .14f * (1 - leg(p).knee));
            }
            Side("Left", p => p.Left, p => p.L);
            Side("Right", p => p.Right, p => p.R);
        }

        static readonly Arm Loose = new(-.69f, .11f, .45f, -.04f);
        static readonly Arm Carry = new(-.55f, .24f, -.12f, .07f, .12f);
        static readonly Arm Sweep = new(-.32f, -.38f, .55f, -.16f, -.18f);
        static readonly Arm Wing = new(.04f, .09f, .32f, -.11f, -.22f);
        static readonly Arm Post = new(-.32f, .59f, .78f, .32f, -.23f);
        static readonly Arm Fold = new(-.42f, .46f, -.61f, .12f, .18f);
        static readonly Arm Drive = new(-.15f, .62f, -.22f, .06f, .09f);
        static readonly Arm Trail = new(-.51f, -.23f, .19f, -.07f);
        static readonly Arm Open = new(.18f, .29f, .54f, .19f, .31f);

        static Pose Ready() => new(-.11f, .055f, -.025f, .055f, Loose, Carry, (.16f, .62f), (.1f, .68f));
        static Pose Float() => new(-.16f, -.035f, .04f, -.065f, Wing, new Arm(.13f, .19f, .11f, -.08f),
            (.12f, .37f), (.39f, .12f));
        static Pose Catch() => new(-.46f, .135f, -.14f, -.16f, Post, Sweep, (.68f, -.45f), (.43f, -.53f));
        static Pose Low() => new(-.29f, .105f, -.065f, .11f, Carry, Trail, (.41f, .06f), (.24f, .18f));
        static Pose Lift() => new(-.045f, -.04f, .025f, .09f, Trail, Loose, (.09f, .76f), (.12f, .71f));
        static Pose Rest() => new(-.055f, .025f, .035f, -.12f, Fold, Loose, (.18f, .51f), (.06f, .79f));
        static Pose Prone() => new(-.035f, .025f, -.025f, .035f, new Arm(.21f, .29f, -.17f, .14f),
            new Arm(-.28f, .18f, .39f, .05f), (.04f, .86f), (.12f, .61f));
        static Pose Supine() => new(.025f, -.035f, .02f, -.06f, new Arm(-.18f, .045f, .63f, -.07f, .25f),
            Loose, (.08f, .76f), (.24f, .32f));
        static Pose Unsteady() => new(-.25f, -.095f, .1f, -.23f, Trail, Loose, (.18f, .38f), (.32f, .22f));

        public static bool Author(MotionDraft d)
        {
            switch (d.Name)
            {
                case "Falling": Fall(d); break;
                case "Land": Land(d); break;
                case "Roll": Roll(d); break;
                case "Backstep": Backstep(d); break;
                case "Damage_01": Recoil(d); break;
                case "Dead_01": Collapse(d); break;
                case "Pickup": Pickup(d); break;
                case "Jump": Jump(d); break;
                case "Upright Hop": Hop(d); break;
                case "Sleep": Sleep(d); break;
                case "Getup": Rise(d); break;
                case "Spell_Heal": Heal(d); break;
                case "Shrug": Shrug(d); break;
                case "Backstab_Stabbed": RearReaction(d); break;
                case "Backstab_Stab": RearAction(d); break;
                case "Backstab_Stabbed_Getup": ProneRise(d); break;
                case "Open_Chest": OpenChest(d); break;
                case "Parry_Stab": FrontAction(d); break;
                case "Parry_Parried": Stumble(d); break;
                case "Parry_Stabbed": FrontReaction(d); break;
                case "Parry_Stabbed_Getup": SupineRise(d); break;
                default: return false;
            }
            return true;
        }

        // Keep the same leading knee and a quiet axial line throughout free fall.
        static void Fall(MotionDraft d) => Play(d,
            (0, Float()),
            (.32f, new Pose(-.13f, -.06f, .025f, -.11f, new Arm(.15f, .04f, .44f, -.17f), Wing,
                (.08f, .46f), (.34f, .21f))),
            (.68f, new Pose(-.205f, -.02f, .06f, -.04f, Wing, new Arm(.22f, .14f, .23f, -.14f),
                (.16f, .29f), (.43f, .04f))),
            (1, Float()));

        static void Land(MotionDraft d) => Play(d,
            (0, Float()),
            (.065f, new Pose(-.25f, .04f, -.04f, -.12f, Drive, Wing, (.21f, .51f), (.31f, .39f))),
            (.16f, Catch()),
            (.26f, new Pose(-.4f, .12f, -.11f, .08f, Post, Trail, (.59f, -.34f), (.36f, -.38f))),
            (.43f, Low()), (.69f, Lift()), (.87f, Ready()), (1, Ready()));

        // Left plant, trailing leg extension, opposite knee drive, then unfold into fall.
        static void Jump(MotionDraft d) => Play(d,
            (0, Low()),
            (.105f, new Pose(-.34f, .16f, -.08f, .15f, Trail, Drive, (.48f, -.19f), (.14f, .16f))),
            (.26f, new Pose(-.08f, -.11f, .03f, .17f, Drive, Sweep, (-.21f, .94f), (.51f, -.11f))),
            (.46f, new Pose(-.23f, -.18f, .09f, .08f, new Arm(.24f, .55f, -.27f, .14f), Trail,
                (-.09f, -.22f), (.81f, -.56f))),
            (.69f, new Pose(-.26f, -.085f, .06f, -.08f, Open, Wing, (.23f, -.19f), (.61f, -.22f))),
            (1, Float()));

        static void Hop(MotionDraft d) => Play(d,
            (0, Ready()),
            (.15f, new Pose(-.31f, .07f, -.04f, .13f, Sweep, Trail, (.49f, -.16f), (.44f, -.11f))),
            (.31f, new Pose(.095f, .025f, .02f, .19f, Open, Drive, (-.06f, .92f), (.02f, .87f))),
            (.52f, new Pose(.025f, -.075f, .045f, .065f, new Arm(.54f, .28f, .32f, .22f),
                new Arm(.38f, .39f, .21f, .15f), (.29f, -.31f), (.48f, -.35f))),
            (.76f, new Pose(-.12f, -.055f, .06f, -.17f, Open, Wing, (.27f, .12f), (.52f, -.06f))),
            (1, Float()));

        // The root owns the revolution. Fold over one shoulder, then find a foot
        // before the locomotion cancel at .70; never wind the spine through a turn.
        static void Roll(MotionDraft d) => Play(d,
            (0, Ready()), (.095f, Low()), (.19f, Catch()),
            (.29f, new Pose(-.55f, .19f, -.18f, -.48f, Drive, Carry, (.69f, -.47f), (-.12f, .43f))),
            (.43f, new Pose(-.68f, .115f, -.12f, -.57f, Fold, Drive, (.84f, -.78f), (.71f, -.67f))),
            (.54f, new Pose(-.57f, .045f, -.05f, -.41f, Carry, Fold, (.52f, -.65f), (.86f, -.49f))),
            (.64f, new Pose(-.39f, -.085f, .09f, .04f, Sweep, Post, (.29f, -.45f), (.56f, .04f))),
            (.71f, new Pose(-.24f, -.12f, .07f, .14f, Trail, Drive, (.09f, .32f), (.38f, .25f))),
            (.86f, Lift()), (1, Ready()));

        static void Backstep(MotionDraft d) => Play(d,
            (0, Ready()), (.12f, Low()),
            (.25f, new Pose(.12f, -.14f, .06f, -.1f, Drive, Carry, (.05f, .85f), (-.22f, .44f))),
            (.44f, new Pose(.055f, -.21f, .12f, -.14f, Post, Fold, (.38f, .11f), (-.14f, .18f))),
            (.59f, new Pose(-.28f, -.1f, .11f, .09f, Wing, Carry, (.41f, .15f), (.26f, -.09f))),
            (.77f, new Pose(-.18f, .08f, -.04f, .1f, Trail, Fold, (.24f, .44f), (.13f, .52f))),
            (1, Ready()));

        static void Recoil(MotionDraft d) => Play(d,
            (0, Ready()),
            (.085f, new Pose(.22f, -.24f, .16f, .24f, Fold, Wing, (.09f, .71f), (.21f, .34f))),
            (.18f, new Pose(.13f, -.29f, .19f, .08f, Carry, Sweep, (.22f, .41f), (.27f, .07f))),
            (.36f, Unsteady()), (.56f, Low()), (.79f, Lift()), (1, Ready()));

        static void Collapse(MotionDraft d) => Play(d,
            (0, Ready()),
            (.06f, new Pose(.16f, .14f, -.11f, .18f, Wing, Trail, (.1f, .56f), (.15f, .48f))),
            (.14f, Unsteady()),
            (.8333333f / d.Length, new Pose(-.38f, -.14f, .17f, -.34f, Loose, Trail,
                (.28f, -.54f), (.51f, -.26f))),
            (.42f, new Pose(-.18f, -.07f, .085f, -.14f, Wing, Loose, (.12f, .12f), (.32f, -.04f))),
            (.66f, Supine()), (1, Supine()));

        static void Pickup(MotionDraft d) => Play(d,
            (0, Ready()),
            (.14f, new Pose(-.2f, -.09f, .07f, -.27f, Trail, Carry, (.32f, .29f), (.17f, .4f))),
            (.33f, new Pose(-.43f, -.16f, .14f, -.21f, Sweep, new Arm(-.53f, .37f, .81f, -.13f),
                (.63f, -.32f), (.38f, -.58f))),
            (.45f, new Pose(-.47f, -.17f, .16f, -.17f, Sweep, new Arm(-.56f, .4f, .84f, .09f),
                (.66f, -.39f), (.4f, -.62f))),
            (.59f, new Pose(-.29f, -.08f, .06f, -.24f, Trail, Fold, (.44f, .02f), (.29f, -.03f))),
            (.77f, new Pose(-.05f, .09f, -.05f, -.15f, Loose, Drive, (.11f, .72f), (.17f, .58f))),
            (.91f, Lift()), (1, Ready()));

        static void OpenChest(MotionDraft d)
        {
            var grip = new Arm(-.27f, .58f, .66f, -.12f, -.16f);
            var pull = new Arm(-.18f, .49f, -.21f, .15f, -.12f);
            var high = new Arm(.32f, .56f, .71f, .21f, -.18f);
            Play(d, (0, Ready()), (.11f, Low()),
                (.24f, new Pose(-.36f, .04f, -.035f, -.16f, grip, grip, (.48f, -.04f), (.36f, .02f))),
                (.37f, new Pose(-.42f, .02f, -.025f, -.09f, grip, grip, (.56f, -.24f), (.42f, -.16f))),
                (.5f, new Pose(-.14f, -.03f, .02f, .06f, pull, pull, (.31f, .29f), (.21f, .37f))),
                (.65f, new Pose(.09f, -.02f, .015f, .19f, high, high, (.12f, .72f), (.04f, .81f))),
                (.73f, new Pose(.045f, .08f, -.04f, .13f, Open, high, (.15f, .67f), (.11f, .7f))),
                (.86f, new Pose(-.22f, .12f, -.08f, -.28f, Trail, Carry, (.29f, .36f), (.14f, .53f))),
                (1, Ready()));
        }

        static void Sleep(MotionDraft d) => Play(d,
            (0, Rest()),
            (.41f, new Pose(-.014f, .04f, .05f, -.09f, new Arm(-.39f, .48f, -.57f, .08f, .15f),
                new Arm(-.65f, .13f, .41f, -.065f), (.2f, .48f), (.07f, .77f))),
            (.78f, new Pose(-.069f, .02f, .03f, -.14f, Fold, Loose, (.17f, .53f), (.055f, .8f))),
            (1, Rest()));

        static void Rise(MotionDraft d) => Play(d,
            (0, Rest()),
            (.19f, new Pose(-.12f, .08f, .07f, -.25f, Carry, Loose, (.33f, .22f), (.09f, .68f))),
            (.38f, new Pose(-.35f, .16f, .13f, -.13f, Drive, Trail, (.59f, -.27f), (.23f, .27f))),
            (.57f, Catch()), (.72f, Low()), (.89f, Lift()), (1, Ready()));

        static void Heal(MotionDraft d) => Play(d,
            (0, Ready()),
            (.17f, new Pose(-.18f, .15f, -.08f, -.16f, Carry, Fold, (.29f, .38f), (.16f, .47f))),
            (.36f, new Pose(-.31f, .06f, -.04f, -.31f, Fold, Fold, (.43f, .06f), (.26f, .14f))),
            (.48f, new Pose(-.08f, -.06f, .03f, .08f, Drive, Fold, (.22f, .42f), (.16f, .53f))),
            (.56f, new Pose(.15f, -.11f, .06f, .27f, new Arm(.41f, .38f, .49f, .22f, .43f),
                Open, (.09f, .78f), (.03f, .84f))),
            (.66f, new Pose(.09f, -.07f, .035f, .17f, Open, Wing, (.13f, .69f), (.09f, .73f))),
            (.8f, Lift()), (1, Ready()));

        static void Shrug(MotionDraft d)
        {
            var ask = new Arm(-.29f, .28f, -.34f, .17f, .56f, .41f);
            var answer = new Arm(-.17f, .21f, -.26f, .23f, .49f, .28f);
            Play(d, (0, Ready()),
                (.16f, new Pose(-.15f, -.08f, .09f, -.12f, Loose, Fold, (.13f, .61f), (.24f, .44f))),
                (.31f, new Pose(.025f, -.13f, .14f, .08f, Carry, ask, (.07f, .78f), (.21f, .51f))),
                (.44f, new Pose(.075f, .065f, -.11f, -.04f, ask, answer, (.21f, .5f), (.11f, .71f))),
                (.59f, new Pose(.04f, .11f, -.14f, .04f, answer, ask, (.24f, .44f), (.09f, .74f))),
                (.76f, new Pose(-.13f, .04f, -.06f, -.09f, Trail, Carry, (.18f, .54f), (.12f, .63f))),
                (1, Ready()));
        }

        // Paired clips have unequal durations. Share a seconds clock through the
        // event and release; root orientation stays external, including on the floor.
        const float Contact = 2.1666667f;
        static void Pair(MotionDraft d, Pose start, Pose gather, Pose approach, Pose brace,
            Pose contact, Pose release, Pose follow, Pose finish)
        {
            float end = 2.39f / d.Length;
            Play(d, (0, start), (.38f / d.Length, gather), (.86f / d.Length, approach),
                (1.84f / d.Length, brace), (Contact / d.Length, contact), (end, release),
                (end + (1 - end) * .46f, follow), (1, finish));
        }

        static readonly Arm Reach = new(-.23f, .61f, .53f, .035f, -.08f);
        static readonly Arm Close = new(-.31f, .52f, .12f, .035f, -.08f);

        static void RearAction(MotionDraft d) => Pair(d, Ready(), Low(),
            new Pose(-.18f, .09f, -.06f, -.07f, Reach, Carry, (.32f, .28f), (.13f, .45f)),
            new Pose(-.24f, .085f, -.04f, -.1f, Close, Trail, (.39f, .11f), (.19f, .32f)),
            new Pose(-.21f, -.065f, .04f, -.05f, Close, Reach, (.35f, .21f), (.08f, .64f)),
            new Pose(-.14f, -.04f, .02f, -.12f, Carry, Close, (.27f, .37f), (.12f, .55f)),
            Lift(), Ready());

        static void RearReaction(MotionDraft d) => Pair(d, Ready(),
            new Pose(-.07f, .055f, .045f, .11f, Carry, Loose, (.13f, .58f), (.14f, .63f)),
            new Pose(.08f, .075f, .045f, .16f, Drive, Carry, (.18f, .51f), (.11f, .55f)),
            new Pose(-.08f, .04f, .035f, -.08f, Carry, Fold, (.26f, .34f), (.19f, .39f)),
            new Pose(.14f, -.035f, -.025f, .21f, Wing, Drive, (.17f, .57f), (.08f, .58f)),
            new Pose(-.26f, -.06f, -.08f, -.25f, Drive, Carry, (.32f, .06f), (.22f, -.14f)),
            new Pose(-.19f, .035f, -.06f, .07f, Post, Reach, (.21f, -.21f), (.08f, .14f)), Prone());

        static void FrontAction(MotionDraft d) => Pair(d, Ready(),
            new Pose(-.22f, .13f, -.09f, .065f, Drive, Trail, (.37f, .19f), (.16f, .41f)),
            new Pose(-.11f, .065f, -.045f, -.05f, Close, Close, (.27f, .38f), (.1f, .57f)),
            new Pose(-.17f, .11f, -.055f, -.12f, Reach, Carry, (.32f, .22f), (.18f, .38f)),
            new Pose(-.085f, -.085f, .03f, .04f, Carry, Reach, (.26f, .42f), (.04f, .75f)),
            new Pose(-.16f, -.055f, .045f, -.08f, Trail, Close, (.29f, .31f), (.15f, .52f)),
            Low(), Ready());

        static void FrontReaction(MotionDraft d) => Pair(d, Unsteady(),
            new Pose(-.16f, -.055f, .065f, -.13f, Loose, Carry, (.19f, .44f), (.26f, .38f)),
            new Pose(-.22f, .04f, .035f, -.18f, Carry, Fold, (.23f, .36f), (.29f, .29f)),
            new Pose(-.27f, .06f, .025f, -.21f, Fold, Close, (.28f, .23f), (.32f, .16f)),
            new Pose(.16f, .015f, -.04f, .19f, Wing, Trail, (.13f, .64f), (.18f, .51f)),
            new Pose(.09f, -.055f, -.075f, .08f, Sweep, Wing, (.23f, .29f), (.34f, .04f)),
            new Pose(-.12f, -.05f, -.035f, -.17f, Carry, Wing, (.31f, .17f), (.49f, -.19f)), Supine());

        static void Stumble(MotionDraft d) => Play(d,
            (0, Ready()),
            (.065f, new Pose(.13f, -.18f, .14f, .17f, Wing, Sweep, (.12f, .59f), (.28f, .18f))),
            (.19f, Unsteady()),
            (.43f, new Pose(-.31f, -.07f, .12f, -.27f, Loose, Carry, (.21f, .29f), (.36f, .11f))),
            (.75f, Unsteady()), (.9f, Lift()), (1, Ready()));

        static void ProneRise(MotionDraft d) => Play(d,
            (0, Prone()),
            (.15f, new Pose(.075f, .04f, -.04f, .23f, Fold, Close, (.08f, .74f), (.14f, .43f))),
            (.32f, new Pose(.12f, .065f, -.06f, .19f, Post, Reach, (.31f, -.19f), (.09f, .27f))),
            (.5f, new Pose(-.25f, .1f, -.08f, .13f, Post, Carry, (.74f, -.46f), (.27f, -.35f))),
            (.66f, Low()), (.84f, Lift()), (1, Ready()));

        static void SupineRise(MotionDraft d) => Play(d,
            (0, Supine()),
            (.13f, new Pose(-.16f, -.05f, .025f, -.32f, Carry, Loose, (.19f, .54f), (.42f, -.02f))),
            (.31f, new Pose(-.44f, -.1f, .08f, -.23f, Drive, Trail, (.42f, .23f), (.69f, -.43f))),
            (.49f, new Pose(-.31f, -.14f, .11f, .025f, Reach, Sweep, (.36f, -.21f), (.61f, -.28f))),
            (.65f, new Pose(-.24f, -.055f, .05f, .11f, Carry, Trail, (.22f, .17f), (.38f, .09f))),
            (.86f, Lift()), (1, Ready()));
    }
}