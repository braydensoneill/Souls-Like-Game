using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BON.Editor
{
    // Editor-only bake. The player needs neither this solver nor a PlayableGraph.
    public sealed class StyleClipAuthoring
    {
        const string Root = "Assets/Data/Animations/Humanoid";
        const string Folder = Root + "/Styles";
        const string Controller = "Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";
        readonly AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        readonly Dictionary<string, AnimationClip> clips = new();
        Animator rig;
        HumanPoseHandler handler;
        HumanPose neutral;
        readonly Dictionary<string, float> ground = new();
        readonly Dictionary<string, int> muscles = new();
        readonly Quaternion[] grip = new Quaternion[2];

        [MenuItem("Tools/Combat/Bake Player Styles")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            var player = Object.FindFirstObjectByType<PlayerAnimatorHandler>();
            if (!player) throw new InvalidOperationException("Open the player scene first.");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            try
            {
                var parent = new GameObject("Style bake");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(parent, scene);
                parent.SetActive(false);
                var copy = Object.Instantiate(player.gameObject, parent.transform, false);
                foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
                    if (behaviour) behaviour.enabled = false;
                copy.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animator = copy.GetComponent<Animator>();
                animator.runtimeAnimatorController = null;
                parent.SetActive(true);
                animator.Rebind();
                using var poses = new HumanPoseHandler(animator.avatar, animator.transform);
                var bake = new StyleClipAuthoring { rig = animator, handler = poses };
                bake.Calibrate();
                bake.Author();
                bake.Install();
                AssetDatabase.SaveAssetIfDirty(bake.controller);
                Debug.Log($"Baked {bake.clips.Count} player style clips.");
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        }

        void Calibrate()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root, "Styles");
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Movement/Idle.anim");
            var low = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Movement/Crouch_Idle_Humanoid.anim");
            var ready = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Movement/OH_Idle_01.anim");
            ready.SampleAnimation(rig.gameObject, 0f);
            handler.GetHumanPose(ref neutral);
            for (int i = 0; i < HumanTrait.MuscleCount; i++) muscles[HumanTrait.MuscleName[i]] = i;
            // Match the existing unsheathed idle at rest. Freeze its lower-body
            // reference rather than copying a footstep or introducing root travel.
            foreach (var binding in AnimationUtility.GetCurveBindings(idle))
            {
                string key = binding.propertyName;
                if (!(key.StartsWith("Root") || key.Contains("Leg ") || key.Contains("Foot") || key.Contains("Toes"))) continue;
                float a = AnimationUtility.GetEditorCurve(idle, binding).Evaluate(0);
                var b = AnimationUtility.GetEditorCurve(low, binding);
                ground[key] = b == null || key.StartsWith("RootQ") ? a : (a + b.Evaluate(0)) * .5f;
            }
            foreach (var slot in rig.GetComponentsInChildren<WeaponHolderSlot>(true))
            {
                if (!slot.isLeftHandSlot && !slot.isRightHandSlot) continue;
                var hand = rig.GetBoneTransform(slot.isLeftHandSlot ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                grip[slot.isLeftHandSlot ? 1 : 0] = Quaternion.Inverse(hand.rotation) * slot.GetMount(false).rotation * WeaponForge.HandPivotRotation;
            }
            if (grip.Any(q => Quaternion.Dot(q,q) < .9f)) throw new InvalidOperationException("Missing hand attachment.");
        }

        // Coordinates relative to the shoulder midpoint in avatar space.
        readonly struct Pose
        {
            public readonly Vector3 r, l, rd, ld;
            public readonly float yaw, lean;
            public Pose(Vector3 right, Vector3 left, Vector3 rightAxis, Vector3 leftAxis, float twist, float pitch)
            { r = right; l = left; rd = rightAxis; ld = leftAxis; yaw = twist; lean = pitch; }
            public Pose Mirror() => new(Flip(l), Flip(r), Flip(ld), Flip(rd), -yaw, lean);
            static Vector3 Flip(Vector3 v) => new(-v.x, v.y, v.z);
            public Pose Shift(float y, float z, float pitch = 0) => new(r + new Vector3(0,y,z), l + new Vector3(0,y,z), rd, ld, yaw, lean + pitch);
        }

        static Pose Staff(Vector3 center, Vector3 axis, float yaw, float pitch)
        {
            Vector3 span = axis.normalized * .19f;
            return new Pose(center - span, center + span, axis, axis, yaw, pitch);
        }

        void Author()
        {
            Pose dual = new(new(.33f,-.36f,.28f),new(-.33f,-.36f,.28f),new(.46f,.12f,1),new(-.46f,.12f,1),0,5);
            Pose cross = new(new(.19f,-.24f,.42f),new(-.19f,-.24f,.35f),new(-.84f,1,.1f),new(.84f,1,.1f),0,6);
            Pose high = new(new(.49f,.09f,.12f),new(-.25f,-.24f,.39f),new(.5f,1,-.22f),new(-.6f,.1f,1),24,2);
            Pose arc = new(new(.29f,.01f,.47f),new(-.39f,-.32f,.13f),new(.56f,.48f,1),new(-1,-.25f,.42f),8,7);
            Pose reach = new(new(.01f,-.13f,.56f),new(-.42f,-.35f,.06f),new(-.58f,-.06f,1),new(-1,.04f,.64f),-17,11);
            Pose finish = new(new(-.13f,-.37f,.32f),new(-.41f,-.1f,.18f),new(-1,-.35f,.48f),new(-.65f,1,.2f),-27,8);
            Pose low = new(new(.44f,-.44f,.02f),new(-.33f,-.19f,.32f),new(.96f,-.41f,.18f),new(-.46f,.67f,1),21,9);
            Pose rise = new(new(.08f,.11f,.45f),new(-.4f,-.39f,.14f),new(-.52f,.92f,.52f),new(-.6f,-.1f,1),-21,1);
            Pose sp = Staff(new(.03f,-.32f,.32f),new(-.65f,.42f,1),12,4);
            Pose guard = Staff(new(0,-.18f,.4f),new(-1,.36f,.07f),0,5);
            Pose draw = Staff(new(.14f,-.25f,.18f),new(-.45f,.16f,1),26,2);
            Pose push = Staff(new(-.025f,-.11f,.43f),new(-.21f,.04f,1),-14,12);
            Pose sweep = Staff(new(-.18f,-.24f,.29f),new(-1,.07f,.63f),-29,9);
            Pose lift = Staff(new(.01f,.13f,.31f),new(-.77f,.85f,.5f),18,-6);
            Pose carry = Staff(new(.015f,-.26f,.29f),new(-.63f,1,.4f),8,6);
            Pose back = new(new(.26f,.12f,-.1f),new(-.34f,-.32f,.24f),new(.28f,1,-.25f),Vector3.forward,12,3);
            foreach (string prefix in new[]{"DW", "SP"})
            {
                bool spear = prefix == "SP";
                Pose idle = spear ? sp : dual, block = spear ? guard : cross;
                Bake(prefix+"_Idle", 2.4f,true,idle,idle.Shift(.016f,.009f,-1),idle);
                Bake(prefix+"_Guard",1.6f,true,block,block.Shift(.012f,-.01f),block);
                Bake(prefix+"_Flinch",.51f,false,block,block.Shift(.07f,-.14f,-10),block.Shift(-.035f,-.08f,-4),block,block);
                Bake(prefix+"_Draw",.72f,false,idle,back,back,idle.Shift(.07f,.02f),idle);
                Bake(prefix+"_Sheathe",.72f,false,idle,idle.Shift(.07f,.02f),back,back,idle);
                Pose travel = spear ? carry : dual;
                foreach (var gait in new[]{("Walk",1f,.03f),("Run",.72f,.055f),("Sprint",.56f,.08f)})
                {
                    float a = gait.Item3;
                    Pose step = spear ? travel.Shift(a,-a*.5f) : new Pose(dual.r+new Vector3(0,a,a),dual.l-new Vector3(0,a,a),dual.rd,dual.ld,0,5);
                    Bake(prefix+"_"+gait.Item1,gait.Item2,true,travel,step,travel,spear ? travel.Shift(-a,.015f) : step.Mirror(),travel);
                }
            }
            foreach (bool left in new[]{false,true})
            {
                Pose Side(Pose p) => left ? p.Mirror() : p;
                string name = left ? "DW_Left" : "DW_Right";
                Bake(name,.91f,false,dual,Side(high),Side(arc),Side(reach),Side(finish),Side(finish.Shift(0,.035f)),dual);
                Bake(name+"_02",.96f,false,dual,Side(low),Side(low.Shift(.05f,.18f)),Side(reach),Side(rise),Side(arc),dual);
            }
            Bake("SP_Light_01",.99f,false,sp,draw,draw.Shift(.08f,.06f),push,push,draw,sp);
            Bake("SP_Light_02",1.06f,false,sp,carry,draw,push.Shift(-.13f,0),sweep,sweep.Shift(-.04f,-.02f),sp);
            Bake("SP_Light_03",1.16f,false,sp,sweep,lift,push,push.Shift(-.19f,0),draw,sp);
            Bake("SP_Charge",.8f,false,sp,draw,draw.Shift(.04f,-.05f,-3));
            Bake("SP_Heavy",1.36f,false,draw,draw.Shift(.04f,-.05f,-3),lift,push,push.Shift(-.2f,0,4),sweep,sp);
            Bake("SP_Parry",.73f,false,guard,guard.Shift(-.08f,-.07f),sweep,guard.Shift(.05f,.02f),guard);
        }

        void PoseArm(bool left, Vector3 target, Vector3 axis)
        {
            var shoulder = rig.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var elbow = rig.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var wrist = rig.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Quaternion hand = Quaternion.FromToRotation(wrist.rotation * grip[left ? 1 : 0] * Vector3.up, axis) * wrist.rotation;
            Vector3 aim = target - shoulder.position;
            float a = Vector3.Distance(shoulder.position,elbow.position), b = Vector3.Distance(elbow.position,wrist.position);
            float d = Mathf.Clamp(aim.magnitude, Mathf.Abs(a-b)+.005f, a+b-.006f);
            float x = (a*a-b*b+d*d)/(2*d);
            Vector3 pole = Vector3.ProjectOnPlane(new Vector3(left ? -.72f : .72f,-1,-.42f),aim).normalized;
            Vector3 bend = aim.normalized*x + pole*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            shoulder.rotation = Quaternion.FromToRotation(elbow.position-shoulder.position,bend)*shoulder.rotation;
            elbow.rotation = Quaternion.FromToRotation(wrist.position-elbow.position,aim.normalized*d-bend)*elbow.rotation;
            wrist.rotation = hand;
        }

        void Bake(string name,float seconds,bool loop,params Pose[] poses)
        {
            var curves = new Dictionary<string,AnimationCurve>();
            foreach (var pair in ground) curves[pair.Key] = AnimationCurve.Constant(0,seconds,pair.Value);
            for (int i=0;i<poses.Length;i++)
            {
                float t = seconds*i/(poses.Length-1);
                var p = poses[i];
                handler.SetHumanPose(ref neutral);
                foreach (var bone in new[]{HumanBodyBones.Spine,HumanBodyBones.Chest})
                {
                    var tr = rig.GetBoneTransform(bone);
                    tr.rotation = Quaternion.Euler(p.lean*.5f,p.yaw*.5f,0)*tr.rotation;
                }
                var neck = rig.GetBoneTransform(HumanBodyBones.Neck);
                if (neck) neck.rotation = Quaternion.Euler(-p.lean*.6f,-p.yaw*.65f,0)*neck.rotation;
                Vector3 center = (rig.GetBoneTransform(HumanBodyBones.LeftUpperArm).position+rig.GetBoneTransform(HumanBodyBones.RightUpperArm).position)*.5f;
                PoseArm(false,center+p.r*rig.humanScale,p.rd);
                PoseArm(true,center+p.l*rig.humanScale,p.ld);
                HumanPose sampled = default;
                handler.GetHumanPose(ref sampled);
                foreach (var muscle in muscles)
                {
                    string key = muscle.Key;
                    if (ground.ContainsKey(key) || key.Contains("Eye") || key.Contains("Jaw")) continue;
                    if (key.Contains("Stretched") || key.Contains("Spread"))
                        key = key.Replace("Left ","LeftHand.").Replace("Right ","RightHand.").Replace(" 1 ",".1 ").Replace(" 2 ",".2 ").Replace(" 3 ",".3 ").Replace(" Spread",".Spread");
                    if (!curves.TryGetValue(key,out var curve)) curves[key] = curve = new AnimationCurve();
                    float value = sampled.muscles[muscle.Value];
                    // Both hands carry a prop; the one-handed calibration pose
                    // otherwise leaves the support fingers splayed on every clip.
                    if (key.EndsWith("Stretched") && !key.Contains("Thumb"))
                        value = key.Contains(".1 ") ? -.55f : -.7f;
                    curve.AddKey(t,Mathf.Clamp(value,-1f,1f));
                }
            }
            foreach (var c in curves.Values)
                for(int k=0;k<c.length;k++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(c,k,AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(c,k,AnimationUtility.TangentMode.ClampedAuto);
                }
            var clip = new AnimationClip { name=name, frameRate=60 };
            AnimationUtility.SetEditorCurves(clip,curves.Keys.Select(k=>EditorCurveBinding.FloatCurve("",typeof(Animator),k)).ToArray(),curves.Values.ToArray());
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime=loop; settings.stopTime=seconds;
            settings.keepOriginalPositionY=true; settings.keepOriginalOrientation=true;
            AnimationUtility.SetAnimationClipSettings(clip,settings);
            AnimationEvent Event(float u,string method) => new() { time=seconds*u, functionName=method };
            if (Attack(name)) AnimationUtility.SetAnimationEvents(clip,new[]{Event(.34f,"OpenDamageCollider"),
                Event(.34f,name=="SP_Heavy" ? "DrainStaminaHeavyAttack" : "DrainStaminaLightAttack"),
                Event(.67f,"CloseDamageCollider"),Event(.67f,"EnableCombo"),Event(.94f,"DisableCombo")});
            if (name=="SP_Parry") AnimationUtility.SetAnimationEvents(clip,new[]{Event(.21f,"EnableIsParrying"),Event(.54f,"DisableIsParrying")});
            string path = Folder+"/"+name+".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing) { EditorUtility.CopySerialized(clip,existing); Object.DestroyImmediate(clip); clip=existing; }
            else AssetDatabase.CreateAsset(clip,path);
            AssetDatabase.SaveAssetIfDirty(clip);
            clips[name]=clip;
        }

        static bool Attack(string n) => n.StartsWith("DW_Right") || n.StartsWith("DW_Left") || n.StartsWith("SP_Light_") || n=="SP_Heavy";
        AnimatorStateMachine Machine(string layer) => controller.layers.Single(l=>l.name==layer).stateMachine;
        AnimatorState State(string layer,string name,Motion motion)
        {
            var machine = Machine(layer);
            var state = machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==name) ?? machine.AddState(name);
            state.motion=motion;
            EditorUtility.SetDirty(state);
            return state;
        }

        void Install()
        {
            var empty = Machine("Override").states.Single(s=>s.state.name=="Empty").state;
            foreach (var pair in clips)
            {
                string n = pair.Key;
                if (!Attack(n) && !n.EndsWith("Flinch") && n!="SP_Parry") continue;
                var state = State("Override",n,pair.Value);
                if (Attack(n)) { state.speedParameter="AttackSpeed"; state.speedParameterActive=true; }
                if (n.EndsWith("Flinch")) state.tag="BlockReaction";
                var exit = state.transitions.FirstOrDefault(t=>t.destinationState==empty) ?? state.AddTransition(empty);
                exit.hasExitTime=true; exit.exitTime=.9f; exit.hasFixedDuration=true; exit.duration=.1f;
                EditorUtility.SetDirty(exit);
            }
            foreach (string prefix in new[]{"DW","SP"})
            {
                string name=prefix+"_Travel";
                var tree = AssetDatabase.LoadAllAssetsAtPath(Controller).OfType<BlendTree>().FirstOrDefault(t=>t.name==name);
                if (!tree) { tree=new BlendTree { name=name,hideFlags=HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(tree,controller); }
                tree.blendType=BlendTreeType.Simple1D; tree.blendParameter="TravelGait"; tree.useAutomaticThresholds=false;
                tree.children=Array.Empty<ChildMotion>();
                tree.AddChild(clips[prefix+"_Idle"],0); tree.AddChild(clips[prefix+"_Walk"],.5f);
                tree.AddChild(clips[prefix+"_Run"],1); tree.AddChild(clips[prefix+"_Sprint"],2);
                EditorUtility.SetDirty(tree);
                State("Ready Arms",name,tree);
                foreach (string side in new[]{"Right","Left"})
                {
                    foreach (string action in new[]{"Draw","Sheathe"})
                        State("Equipment "+side,prefix+"_"+action,clips[prefix+"_"+action]);
                    if(prefix=="DW") State("Guard "+side,"DW_Guard",clips["DW_Guard"]);
                }
            }
            State("Guard Two-Handed","SP_Guard",clips["SP_Guard"]);
            var charge=State("Heavy Charge","SP_Charge",clips["SP_Charge"]);
            charge.timeParameter="ChargePoseTime"; charge.timeParameterActive=true;
            EditorUtility.SetDirty(controller);
        }
    }
}