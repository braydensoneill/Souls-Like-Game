using System;
using UnityEngine;

namespace BON.Editor
{
    // An arc is a sequence of silhouettes, not an adjustment to another swing.
    // Values are Humanoid muscles. Positive reach moves the arm across the front.
    internal static class PlayerArcPoses
    {
        readonly struct Arm
        {
            public readonly float lift, reach, twist, elbow, roll, wrist, tilt;
            public Arm(float y, float x, float spin, float extension, float palm, float flick, float bank)
            { lift=y; reach=x; twist=spin; elbow=extension; roll=palm; wrist=flick; tilt=bank; }
        }

        readonly struct Beat
        {
            public readonly float turn, pitch, lean, load;
            public readonly Arm lead, other;
            public Beat(float yaw, float bow, float bank, float compression, Arm a, Arm b)
            { turn=yaw; pitch=bow; lean=bank; load=compression; lead=a; other=b; }
        }

        static readonly Arm Low = new(-.62f,.18f,-.12f,.18f,-.15f,-.06f,.12f);
        static readonly Arm Open = new(-.46f,.27f,-.19f,-.1f,-.22f,.05f,.14f);
        static readonly Arm Tuck = new(-.5f,.48f,-.25f,-.39f,-.24f,.14f,.12f);
        static readonly Arm Counter = new(-.43f,-.09f,.06f,.06f,-.12f,-.05f,.11f);
        static readonly Arm Gather = new(-.32f,.06f,.14f,-.18f,-.26f,.09f,.18f);
        static readonly Arm Trail = new(-.3f,-.36f,.12f,.49f,-.14f,-.15f,.22f);
        static readonly Arm Wing = new(-.04f,-.17f,.2f,.3f,-.29f,.08f,.23f);
        static readonly Arm High = new(.32f,-.18f,.34f,-.26f,-.24f,.23f,.29f);
        static readonly Arm Coil = new(.11f,-.38f,.28f,.15f,-.37f,.21f,.2f);
        static readonly Arm Sweep = new(-.02f,.28f,-.09f,.84f,-.19f,.03f,.05f);
        static readonly Arm Across = new(-.19f,.78f,-.38f,.52f,.11f,-.26f,-.13f);
        static readonly Arm CutLow = new(-.53f,.68f,-.47f,.21f,.25f,-.23f,-.27f);
        static readonly Arm Rise = new(.23f,.57f,.12f,.58f,.04f,.21f,-.16f);
        static readonly Arm RestL = new(-.41f,.47f,-.24f,.14f,-.26f,.07f,.08f);
        static readonly Arm RestR = new(-.53f,.09f,.03f,-.24f,-.2f,-.02f,.13f);
        static readonly Beat Ready = new(.06f,-.115f,.025f,.24f,Low,Open);
        static readonly Beat Staff = new(.2f,-.13f,.04f,.26f,RestR,RestL);

        static void Score(MotionDraft d, bool left, float[] time, params Beat[] beats)
        {
            float side = left ? -1f : 1f;
            if (beats.Length != time.Length) throw new InvalidOperationException(d.Name);
            void Track(string key, float lag, Func<Beat,float> read)
            {
                var times = new float[time.Length];
                var values = new float[time.Length];
                for (int i=0; i<time.Length; i++)
                {
                    float width = i==0 || i==time.Length-1 ? 0 : Mathf.Min(.13f/d.Length, time[i]-time[i-1], time[i+1]-time[i]);
                    // Keep the chain seam exact even though individual joints lead
                    // and follow one another through the middle of each arc.
                    bool seam = d.Name.StartsWith("DW_") && (Mathf.Approximately(time[i], .15f) || Mathf.Approximately(time[i], .67f));
                    times[i] = time[i] + (seam ? 0f : width*lag);
                    values[i] = read(beats[i]);
                }
                d.Keys(key,times,values);
            }
            Track("Spine Twist Left-Right",-.34f,p=>side*p.turn*.46f);
            Track("Chest Twist Left-Right",-.19f,p=>side*p.turn*.78f);
            Track("UpperChest Twist Left-Right",-.12f,p=>side*p.turn*.29f);
            Track("Spine Front-Back",-.24f,p=>p.pitch*.73f);
            Track("Chest Front-Back",-.08f,p=>p.pitch*.48f-.04f*p.load);
            Track("Spine Left-Right",-.18f,p=>side*p.lean*.46f);
            Track("Chest Left-Right",0,p=>side*p.lean*.73f);
            Track("Neck Turn Left-Right",-.35f,p=>-side*p.turn*.5f);
            Track("Head Turn Left-Right",-.28f,p=>-side*p.turn*.26f);
            Track("Head Nod Down-Up",.09f,p=>-.42f*p.pitch-.04f);
            Track("Head Tilt Left-Right",.15f,p=>-.37f*side*p.lean);
            foreach (bool lead in new[]{true,false})
            {
                string arm = left==lead ? "Left " : "Right ";
                Arm A(Beat p) => lead ? p.lead : p.other;
                float shift = lead ? 0 : -.14f;
                Track(arm+"Shoulder Front-Back",-.28f+shift,p=>A(p).reach*.42f-.04f);
                Track(arm+"Shoulder Down-Up",-.19f+shift,p=>A(p).lift*.34f+.075f*p.load);
                Track(arm+"Arm Down-Up",-.07f+shift,p=>A(p).lift+.11f);
                Track(arm+"Arm Front-Back",shift,p=>-.92f*A(p).reach);
                Track(arm+"Arm Twist In-Out",.08f+shift,p=>.25f+.67f*A(p).twist);
                Track(arm+"Forearm Stretch",.08f+shift,p=>A(p).elbow);
                Track(arm+"Forearm Twist In-Out",.16f+shift,p=>.14f-.88f*A(p).roll);
                Track(arm+"Hand Down-Up",.27f+shift,p=>.14f+1.35f*A(p).wrist);
                Track(arm+"Hand In-Out",.32f+shift,p=>.88f+.46f*A(p).tilt);
                Track(arm+"Upper Leg Front-Back",-.31f,p=>(lead ? .34f : .1f)-.48f*p.load+(lead ? -.08f : .08f)*p.turn);
                Track(arm+"Upper Leg In-Out",-.24f,p=>(lead ? .18f : .46f)+.12f*p.load);
                Track(arm+"Lower Leg Stretch",-.27f,p=>.51f-.49f*p.load);
                Track(arm+"Foot Up-Down",-.15f,p=>(lead ? -.54f : -.2f)-.11f*p.load);
            }
        }

        // Local to the active hand. The outgoing arm clears below the next
        // shoulder instead of reversing the slash to get back to ready.
        static void DualSlash(MotionDraft d, bool left, bool level)
        {
            var rest = new Arm(-.41f,.14f,-.13f,.34f,-.13f,.08f,.12f);
            var clear = new Arm(-.51f,.35f,-.16f,.12f,-.12f,.02f,.12f);
            var gather = new Arm(-.26f,-.04f,.06f,.08f,-.2f,.09f,.13f);
            var counter = new Arm(-.52f,.02f,-.08f,.26f,-.06f,.02f,.05f);
            var draw = new Arm(-.46f,-.16f,.07f,.28f,-.12f,.05f,.12f);
            var wind = level ? new Arm(-.3f,-.25f,.12f,.18f,-.16f,.09f,.12f)
                             : new Arm(.21f,-.19f,.27f,.08f,-.27f,.23f,.18f);
            var launch = level ? new Arm(-.24f,left ? -.24f : -.12f,.11f,.54f,-.17f,.08f,.15f)
                               : new Arm(.18f,left ? -.2f : -.06f,.26f,.53f,-.21f,.16f,.21f);
            var outside = new Arm(level ? -.2f : .1f,.17f,.09f,.71f,-.14f,.06f,.17f);
            var center = new Arm(level ? -.15f : -.06f,.43f,-.06f,.81f,-.04f,.01f,.13f);
            var across = new Arm(level ? -.1f : -.26f,left ? .67f : .81f,-.22f,.7f,.1f,-.13f,.07f);
            var exit = new Arm(level ? -.19f : -.4f,left ? .6f : .76f,-.24f,.52f,.14f,-.16f,.1f);
            var home = new Beat(0,-.1f,0,.28f,rest,rest);
            float open=d.EventTime("OpenDamageCollider"), close=d.EventTime("CloseDamageCollider");
            float At(float u) => Mathf.Lerp(open,close,u);
            float turn=level ? .47f : .51f;
            // The drawn stance is staggered. Compensate in the middle of the arc
            // only, keeping the handoff pose independent of the stride phase.
            float startTurn=turn+(left ? .15f : 0f);
            float finishTurn=turn+(left ? 0f : .23f);
            Score(d,left,new[]{0,.15f,open*.83f,open,At(.17f),At(.36f),At(.55f),At(.76f),close,.78f,.9f,1},
                home,
                new(.23f,-.12f,.035f,.33f,gather,clear),
                new(startTurn,-.085f,.105f,.44f,wind,rest),
                new(startTurn*.94f,-.12f,.08f,.48f,launch,counter),
                new(turn*.42f,-.15f,.045f,.5f,outside,draw),
                new(-.075f,-.19f,-.015f,.53f,center,draw),
                new(-finishTurn*.86f,-.2f,-.065f,.51f,across,counter),
                new(-finishTurn,-.16f,-.085f,.43f,exit,rest),
                new(-.23f,-.12f,-.035f,.33f,clear,gather),
                new(-.12f,-.11f,-.02f,.3f,Low,rest),
                home,home);
        }

        static void Swing(MotionDraft d, bool left, bool rising, bool wide, bool heavy)
        {
            // The launch is already visible at the trimmed entry. Concentrate the
            // change of direction inside the open window, leaving room to overshoot.
            float open=d.EventTime("OpenDamageCollider"), close=d.EventTime("CloseDamageCollider");
            float At(float u) => Mathf.Lerp(open,close,u);
            float turn = heavy ? .64f : wide ? .57f : .46f;
            var home = wide ? Ready : new Beat(.09f,-.11f,.02f,.25f,Low,RestL);
            var wind = rising ? Trail : High;
            var drive = rising ? new Arm(-.34f,-.02f,.06f,.62f,-.33f,-.06f,.19f) : Wing;
            var end = rising ? Rise : CutLow;
            Score(d,left,new[]{0,open*.47f,open*.81f,open,At(.23f),At(.47f),At(.72f),close,Mathf.Lerp(close,1,.43f),1},
                home,
                new(.38f,-.095f,.09f,.38f,rising ? Trail : Coil,Open),
                new(turn,rising ? -.28f : .025f,.17f,.61f,wind,Tuck),
                new(turn*.84f,-.14f,.095f,.53f,drive,Tuck),
                new(.08f,-.22f,-.025f,.46f,Sweep,wide ? Counter : Low),
                new(-turn*.7f,-.24f,-.16f,.72f,rising ? Rise : Across,wide ? Trail : Counter),
                new(-turn,-.16f,-.17f,.64f,rising ? High : end,wide ? Counter : Open),
                new(-turn*.87f,-.15f,-.12f,.44f,rising ? Wing : Low,wide ? Gather : Open),
                new(-.12f,-.14f,-.04f,.29f,Open,wide ? Gather : Open),home);
        }

        static void Paired(MotionDraft d, bool spear, int variation)
        {
            float a = d.EventTime("OpenDamageCollider"), b = d.EventTime("CloseDamageCollider");
            float At(float u) => Mathf.Lerp(a,b,u);
            bool heavy=variation==4, high=variation>=3, reverse=variation==2;
            var gather = new Beat(reverse ? -.37f : .48f,high ? -.03f : -.2f,.11f,.63f,
                high ? High : reverse ? Tuck : Trail, high ? Rise : reverse ? Wing : Open);
            var extend = new Arm(-.13f,.52f,-.14f,.86f,-.1f,-.14f,.03f);
            var guide = new Arm(-.19f,.4f,-.14f,.8f,-.25f,.09f,-.07f);
            var settle = new Beat(-.33f,-.21f,-.1f,.55f,CutLow,RestL);
            Score(d,false,new[]{0,a*.49f,a*.84f,a,At(.22f),At(.49f),At(.79f),b,Mathf.Lerp(b,1,.45f),1},
                heavy ? gather : Staff,
                new(.24f,-.1f,.04f,.39f,high ? Coil : RestR,RestL),gather,
                new(reverse ? -.22f : .29f,-.16f,.06f,.53f,high ? Rise : Open,RestL),
                new(.02f,-.25f,-.02f,.62f,Sweep,guide),
                new(reverse ? .32f : -.38f,heavy ? -.43f : -.31f,-.12f,.76f,spear && !reverse ? extend : Across,guide),
                reverse ? new(.44f,-.13f,.13f,.51f,Wing,Tuck) : settle,
                reverse ? new(.26f,-.12f,.06f,.37f,Open,RestL) : settle,
                new(.05f,-.16f,.04f,.29f,RestR,Tuck),Staff);
            // Keep paired grips together: the large arc comes from the ribcage,
            // not two independent reaching gestures.
            string contact = spear ? "SP_Idle" : "TH_Idle_01";
            foreach(string arm in new[]{"Left ","Right "})
            {
                float lift = high ? .41f : reverse ? -.16f : .24f;
                float wind = reverse ? -.22f : .18f;
                void Joint(string joint,float prep,float reach,float follow)
                {
                    float g=d.Grip(contact,arm+joint);
                    d.Keys(arm+joint,new[]{0,a*.52f,a*.84f,a,At(.29f),At(.52f),At(.78f),b,1},
                        g,g+.57f*prep,g+prep,g+prep*.88f,g+reach*.7f,g+reach,g+follow,g+follow*.72f,g);
                }
                Joint("Arm Down-Up",lift,.17f,-lift*.31f);
                Joint("Arm Front-Back",wind,-.25f,-wind);
                Joint("Arm Twist In-Out",.09f,.035f,-.085f);
                Joint("Forearm Stretch",-.26f,.34f,.14f);
                Joint("Forearm Twist In-Out",.035f,-.08f,-.12f);
                Joint("Hand Down-Up",.18f,-.05f,-.17f);
                Joint("Hand In-Out",-.04f,.05f,.08f);
            }
        }

        static void Brace(MotionDraft d,bool spear,bool recoil)
        {
            string anchor=spear ? "SP_Guard" : "DW_Guard";
            foreach(string arm in new[]{"Left ","Right "})
            foreach(string joint in new[]{"Shoulder Front-Back","Shoulder Down-Up","Arm Down-Up","Arm Front-Back","Arm Twist In-Out","Forearm Stretch","Forearm Twist In-Out","Hand Down-Up","Hand In-Out"})
            {
                float g=d.Grip(anchor,arm+joint);
                float delta=joint switch {"Arm Down-Up"=>.055f, "Forearm Stretch"=>-.13f, "Shoulder Down-Up"=>.06f, "Shoulder Front-Back"=>-.05f, _=>0f};
                if(recoil) d.Keys(arm+joint,new[]{0f,.07f,.19f,.38f,.62f,1f},g,g+delta*.65f,g+delta,g+delta*.28f,g-delta*.12f,g);
                else d.Set(arm+joint,g,g+delta*.11f,g);
            }
        }

        public static bool Author(MotionDraft d)
        {
            string n=d.Name;
            switch(n)
            {
                case "DW_Right": case "DW_Left": case "DW_Right_02": case "DW_Left_02":
                    DualSlash(d,n.Contains("Left"),n.EndsWith("02")); return true;
                case "OH_Sword_Light_Attack_Right_01": case "OH_Sword_Light_Attack_Left_01":
                case "OH_Sword_Light_Attack_Left_02": case "OH_Sword_Light_Attack_Right_02": case "OH_Heavy_Attack_01":
                    Swing(d,n.Contains("Left"),n.EndsWith("02"),n.StartsWith("DW_"),n.Contains("Heavy")); return true;
                case "TH_Sword_Light_Attack_01": case "TH_Sword_Light_Attack_02":
                case "SP_Light_01": case "SP_Light_02": case "SP_Light_03": case "SP_Heavy":
                    Paired(d,n.StartsWith("SP_"),n.EndsWith("Heavy") ? 4 : n[n.Length-1]-'0'); return true;
                case ChargeAnimationRules.PreviewClipName:
                    d.Set("Chest Front-Back",-.07f,-.14f); return true; // matched to the new opening pose after baking
            }
            bool staff=n.StartsWith("SP_");
            if (!staff && !n.StartsWith("DW_")) return false;
            Beat idle=staff ? Staff : Ready;
            Beat guard=new(.03f,-.18f,-.02f,.53f,staff ? Open : Tuck,staff ? RestL : Tuck);
            Beat reach=new(.24f,-.035f,.08f,.29f,High,staff ? Open : Trail);
            switch(n.Substring(3))
            {
                case "Walk": case "Run": case "Sprint": case "Idle":
                    float w=n.EndsWith("Idle") ? .04f : n.EndsWith("Walk") ? .18f : n.EndsWith("Run") ? .28f : .36f;
                    Arm Carry(float s) => new(-.52f+w*.3f,.19f+s*w,-.13f,.16f-w*.5f+s*w*.32f,-.16f,.06f,.14f);
                    Score(d,false,new[]{0f,.18f,.37f,.5f,.68f,.87f,1},idle,
                        new(w,-.11f,.045f,.34f,staff ? RestR : Carry(1),staff ? RestL : Carry(-1)),
                        new(.06f,-.16f,0,.38f,idle.lead,idle.other),idle,
                        new(-w,-.11f,-.045f,.34f,staff ? RestR : Carry(-1),staff ? RestL : Carry(1)),
                        new(-.06f,-.16f,0,.38f,idle.lead,idle.other),idle); break;
                case "Guard": Score(d,false,new[]{0f,.43f,1},guard,new(.055f,-.15f,.01f,.46f,guard.lead,guard.other),guard); Brace(d,staff,false); break;
                case "Flinch": Score(d,false,new[]{0f,.1f,.23f,.46f,.75f,1},guard,
                    new(.1f,.08f,.08f,.69f,Tuck,Open),new(.16f,.19f,.13f,.78f,Open,Tuck),
                    new(-.05f,-.24f,-.06f,.64f,guard.lead,guard.other),guard,guard); Brace(d,staff,true); break;
                case "Draw": Score(d,false,new[]{0f,.24f,.5f,.73f,1},Ready,new(.16f,-.08f,0,.38f,Wing,Low),reach,new(.18f,-.14f,.06f,.4f,Open,Tuck),idle); break;
                case "Sheathe": Score(d,false,new[]{0f,.22f,.5f,.82f,1},idle,new(.22f,-.09f,.04f,.32f,Open,Tuck),reach,new(.12f,-.12f,0,.3f,Wing,Low),Ready); break;
                case "Parry": Score(d,false,new[]{0f,.14f,.28f,.44f,.7f,1},guard,new(.31f,-.12f,.09f,.64f,Coil,Tuck),new(-.18f,-.17f,-.1f,.42f,Sweep,RestL),new(-.45f,.02f,-.14f,.55f,Across,Wing),Staff,guard); break;
                case "Charge": Score(d,false,new[]{0f,.38f,.82f,1},Staff,new(.21f,-.19f,.1f,.45f,Open,Tuck),reach,new(.48f,-.03f,.11f,.63f,High,Rise)); break;
                default: return false;
            }
            return true;
        }
    }
}