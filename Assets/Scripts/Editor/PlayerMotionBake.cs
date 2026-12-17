using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BON.Editor
{
    internal sealed class MotionDraft
    {
        readonly AnimationClip source;
        readonly Dictionary<string, AnimationClip> references;
        readonly Dictionary<string, AnimationCurve> authored = new();
        static readonly HashSet<string> Body = new(HumanTrait.MuscleName.Where(n => !n.Contains("Stretched") && !n.Contains("Spread") && !n.Contains("Eye") && !n.Contains("Jaw")));
        static EditorCurveBinding Binding(string key) => EditorCurveBinding.FloatCurve("",typeof(Animator),key);
        public string Name => source.name;
        public float Length => source.length;
        public bool Loop => source.isLooping;
        public int Tracks => authored.Count;
        public MotionDraft(AnimationClip clip, Dictionary<string,AnimationClip> refs) { source=clip; references=refs; }

        public float EventTime(string method) => source.events.First(e=>e.functionName==method).time / Length;

        // A single phase marker keeps new strides in sync with the existing foot IK.
        public float Phase
        {
            get
            {
                bool lateral = Name.Contains("_L_") || Name.Contains("_R_") || Name.Contains("Strafe");
                bool backwards = Name.Contains("_B") || Name.Contains("Backward");
                float sign = lateral ? (Name.Contains("Left") || Name.Contains("_L_") ? 1 : -1) : backwards ? 1 : -1;
                var curve=AnimationUtility.GetEditorCurve(source,Binding(lateral ? "Left Upper Leg In-Out" : "Left Upper Leg Front-Back"));
                if (curve==null) return 0f;
                float best=float.NegativeInfinity, phase=0;
                for (int i=0;i<96;i++)
                {
                    float t=i/96f, v=sign*curve.Evaluate(t*Length);
                    if(v>best) { best=v; phase=t; }
                }
                return phase;
            }
        }

        public float Grip(string reference,string key)
        {
            var clip=references[reference];
            var curve=AnimationUtility.GetEditorCurve(clip,Binding(key));
            return curve?.Evaluate(clip.length*.5f) ?? Rest(key);
        }

        public void ContactArms()
        {
            foreach(string side in new[]{"Right ","Left "})
            foreach(string joint in new[]{"Arm Down-Up","Arm Front-Back","Arm Twist In-Out","Forearm Stretch","Forearm Twist In-Out","Hand Down-Up","Hand In-Out","Shoulder Front-Back","Shoulder Down-Up"})
            {
                float g=Grip("TH_Idle_01",side+joint);
                float pulse=joint=="Shoulder Down-Up" ? .04f : joint=="Forearm Stretch" ? -.045f : 0f;
                Set(side+joint,g,g+pulse,g,g-pulse*.6f,g);
            }
        }

        // Fit a new split stance to the preserved root height. A uniform knee
        // angle sinks into the floor on clips with a deep vertical excursion.
        public void Plant(float stagger = .14f)
        {
            var height=AnimationUtility.GetEditorCurve(source,Binding("RootT.y"));
            if(height==null) return;
            const int count=32;
            foreach(string side in new[]{"Left ","Right "})
            {
                float sign=side=="Left " ? 1 : -1;
                var thigh=new float[count+1]; var width=new float[count+1];
                var knee=new float[count+1]; var ankle=new float[count+1];
                for(int i=0;i<=count;i++)
                {
                    float t=i/(float)count;
                    float drop=Mathf.Clamp01((.965f-height.Evaluate(t*Length))/.51f);
                    float shift=sign*stagger*(1f-.35f*drop);
                    thigh[i]=.4f-1.48f*drop-shift;
                    width[i]=.14f+.81f*drop+shift*.54f;
                    knee[i]=.71f-1.48f*drop-.05f*sign;
                    ankle[i]=-.24f-.19f*drop+shift;
                }
                Set(side+"Upper Leg Front-Back",thigh);
                Set(side+"Upper Leg In-Out",width);
                Set(side+"Lower Leg Stretch",knee);
                Set(side+"Foot Up-Down",ankle);
            }
        }

        public void Set(string key,params float[] values) => Keys(key,Enumerable.Range(0,values.Length).Select(i=>i/(values.Length-1f)).ToArray(),values);

        public void Keys(string key,float[] times,params float[] values)
        {
            if (!Body.Contains(key) || times.Length<2 || times.Length!=values.Length || times[0]!=0 || times[^1]!=1)
                throw new InvalidOperationException($"{Name}: invalid {key} ({times.Length} times, {values.Length} keys)");
            var keys=new Keyframe[times.Length];
            for (int i=0;i<times.Length;i++)
            {
                if (!float.IsFinite(values[i]) || !float.IsFinite(times[i]) || (i>0 && times[i]<=times[i-1]))
                    throw new InvalidOperationException($"{Name}: invalid {key} at {times[i]}");
                float value=Loop && i==values.Length-1 ? values[0] : values[i];
                keys[i]=new Keyframe(times[i]*Length,Mathf.Clamp(value,-1,1));
            }
            // Monotone cubic tangents keep moving through contact without easing
            // to a stop on each key. Extrema settle; loops share a seam tangent.
            for (int i=0;i<keys.Length;i++)
            {
                if (!Loop && (i==0 || i==keys.Length-1)) continue;
                var prev=keys[i==0 ? keys.Length-2 : i-1];
                var next=keys[i==keys.Length-1 ? 1 : i+1];
                float a=(keys[i].value-prev.value)/(keys[i].time-prev.time+(i==0 ? Length : 0));
                float b=(next.value-keys[i].value)/(next.time-keys[i].time+(i==keys.Length-1 ? Length : 0));
                keys[i].inTangent=keys[i].outTangent=a*b>0 ? 2*a*b/(a+b) : 0;
            }
            authored[key]=new AnimationCurve(keys);
        }

        static float Rest(string n)
        {
            if (n.EndsWith(" Arm Down-Up")) return -.72f;
            if (n.EndsWith(" Arm Front-Back")) return .12f;
            if (n.EndsWith(" Forearm Stretch")) return .48f;
            if (n.EndsWith(" Upper Leg Front-Back")) return .05f;
            if (n.EndsWith(" Lower Leg Stretch")) return .83f;
            return 0;
        }

        public AnimationClip Compile()
        {
            // These stationary interactions previously carried nearly a quarter
            // turn of pitch in the root in addition to the keyed spine bend.
            if (Name=="Land" || Name=="Pickup" || Name=="Open_Chest")
            {
                float[] pitch = Name switch {
                    "Land" => new[]{8f,19f,26f,24f,16f,9f,6f},
                    "Pickup" => new[]{6f,14f,25f,27f,17f,8f,6f},
                    _ => new[]{5f,11f,21f,16f,7f,10f,5f}
                };
                var roots = pitch.Select(x=>Quaternion.Euler(x,0,0)).ToArray();
                for(int axis=0;axis<4;axis++)
                {
                    var original=AnimationUtility.GetEditorCurve(source,Binding("RootQ."+"xyzw"[axis]));
                    if (original==null) continue;
                    roots[0][axis]=original.Evaluate(0);
                    roots[^1][axis]=original.Evaluate(Length);
                }
                for(int k=1;k<roots.Length;k++)
                    if(Quaternion.Dot(roots[k-1],roots[k])<0) roots[k]=Quaternion.Lerp(roots[k-1],roots[k],1f);
                for (int axis=0;axis<4;axis++)
                {
                    var curve=new AnimationCurve();
                    for(int k=0;k<roots.Length;k++) curve.AddKey(Length*k/(roots.Length-1f),roots[k][axis]);
                    for(int k=0;k<roots.Length;k++) curve.SmoothTangents(k,0);
                    authored["RootQ."+"xyzw"[axis]]=curve;
                }
            }
            if(Name.Contains("_Attack_") || Name.Contains("_guard_block_") || Name=="TH_Block_React_Humanoid" ||
               Name.StartsWith("Parry_Parry_") || Name=="Land" || Name=="Pickup" || Name=="Open_Chest" || Name=="Spell_Heal")
            Plant(Name=="Land" ? .05f : .14f);
            // The template carries the engine's imported root, avatar IK, finger
            // contact and event data. No original limb or torso curves survive.
            var clip=Object.Instantiate(source);
            clip.name=Name;
            clip.hideFlags=HideFlags.None;
            foreach(var key in Body)
                if (!authored.ContainsKey(key)) authored[key]=AnimationCurve.Constant(0,Length,Rest(key));
            AnimationUtility.SetEditorCurves(clip,authored.Keys.Select(Binding).ToArray(),authored.Values.ToArray());
            return clip;
        }
    }

    public static class PlayerMotionBake
    {
        const string BasePath="Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";
        const string Output="Assets/Data/Animations/Humanoid/PlayerMotion";
        const string MapPath=Output+"/Experimental.overrideController";

        static void MatchPreview(Dictionary<string,AnimationClip> clips)
        {
            var opener=clips[ChargeAnimationRules.PreviewSourceAttackName];
            var preview=clips[ChargeAnimationRules.PreviewClipName];
            float end=preview.length;
            foreach(var binding in AnimationUtility.GetCurveBindings(preview))
            {
                if (binding.type!=typeof(Animator) || !HumanTrait.MuscleName.Contains(binding.propertyName)) continue;
                var curve=AnimationUtility.GetEditorCurve(opener,binding);
                if(curve==null) continue;
                var keys=curve.keys.Where(k=>k.time<end).ToList();
                keys.Add(new Keyframe(end,curve.Evaluate(end)));
                AnimationUtility.SetEditorCurve(preview,binding,new AnimationCurve(keys.ToArray()));
            }
        }

        [MenuItem("Tools/Player/Bake Dual Slashes Only")]
        public static void BuildDualSlashes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake in Edit Mode.");
            var map = Resources.Load<AnimatorOverrideController>("DualSwingMotion");
            var entries = new List<KeyValuePair<AnimationClip,AnimationClip>>();
            map.GetOverrides(entries);
            var targets = entries.Where(p => p.Value && p.Key != p.Value).ToArray();
            var names = new HashSet<string>{"DW_Right","DW_Left","DW_Right_02","DW_Left_02"};
            if (targets.Length != 4 || !names.SetEquals(targets.Select(p => p.Key.name)))
                throw new InvalidOperationException("Expected exactly four mapped dual swings.");
            foreach (var pair in targets)
            {
                var draft = new MotionDraft(pair.Key, null);
                if (!PlayerArcPoses.Author(draft) || AssetDatabase.GetAssetPath(pair.Value) != Output+"/"+pair.Key.name+".anim")
                    throw new InvalidOperationException("Unexpected dual target: "+pair.Key.name);
                var clip = draft.Compile();
                try
                {
                    Validate(pair.Key,clip);
                    EditorUtility.CopySerialized(clip,pair.Value);
                    AssetDatabase.SaveAssetIfDirty(pair.Value);
                }
                finally { Object.DestroyImmediate(clip); }
            }
        }

        [MenuItem("Tools/Player/Bake Player Motions")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake in Edit Mode.");
            PlayerComboSetup.Build();
            var basis=AssetDatabase.LoadAssetAtPath<AnimatorController>(BasePath);
            var map=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(MapPath);
            if(map && map.runtimeAnimatorController!=basis) throw new InvalidOperationException("Unexpected PlayerMotion base controller.");
            var sources=basis.animationClips.Distinct().ToDictionary(c=>c.name);
            var drafts=new Dictionary<string,AnimationClip>();
            var overrides=new List<KeyValuePair<AnimationClip,AnimationClip>>();
            int tracks=0;
            try
            {
                foreach(var source in sources.Values)
                {
                    var d=new MotionDraft(source,sources);
                    if(!PlayerGaits.Author(d) && !PlayerActions.Author(d) && !PlayerEquipmentPoses.Author(d) && !PlayerArcPoses.Author(d)) continue;
                    tracks+=d.Tracks;
                    drafts.Add(d.Name,d.Compile());
                }
                if(drafts.Count<114) throw new InvalidOperationException("Missing recipes: "+string.Join(", ",sources.Keys.Except(drafts.Keys)));
                MatchPreview(drafts);
                foreach(var entry in drafts) Validate(sources[entry.Key],entry.Value);
                if(!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets/Data/Animations/Humanoid","PlayerMotion");
                foreach(var entry in drafts)
                {
                    string path=Output+"/"+entry.Key+".anim";
                    var saved=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if(saved) EditorUtility.CopySerialized(entry.Value,saved);
                    else { saved=entry.Value; AssetDatabase.CreateAsset(saved,path); }
                    AssetDatabase.SaveAssetIfDirty(saved);
                    overrides.Add(new KeyValuePair<AnimationClip,AnimationClip>(sources[entry.Key],saved));
                }
                if(!map) { map=new AnimatorOverrideController(basis); AssetDatabase.CreateAsset(map,MapPath); }
                map.ApplyOverrides(overrides);
                EditorUtility.SetDirty(map);
                AssetDatabase.SaveAssetIfDirty(map);
                ValidateLibrary();
                Debug.Log($"Player motion bake: {overrides.Count} clips, {tracks} absolute authored muscle tracks.");
            }
            finally { foreach(var clip in drafts.Values) if(clip && !EditorUtility.IsPersistent(clip)) Object.DestroyImmediate(clip); }
        }

        static void Validate(AnimationClip source,AnimationClip clip)
        {
            if(!clip || !clip.isHumanMotion || source.isLooping!=clip.isLooping || Mathf.Abs(source.length-clip.length)>.001f ||
                (source.averageSpeed-clip.averageSpeed).sqrMagnitude>.0001f ||
                !source.events.Select(e=>(e.functionName,e.time)).SequenceEqual(clip.events.Select(e=>(e.functionName,e.time))))
                throw new InvalidOperationException($"{source.name}: changed duration, rig, travel, loop, or events.");
        }

        [MenuItem("Tools/Player/Validate Player Motions")]
        public static void ValidateLibrary()
        {
            var map=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(MapPath);
            if(!map) throw new InvalidOperationException("Bake the player motions first.");
            var entries=new List<KeyValuePair<AnimationClip,AnimationClip>>();
            map.GetOverrides(entries);
            foreach(var pair in entries)
            {
                if(!pair.Value && AssetDatabase.LoadAssetAtPath<AnimationClip>(Output+"/"+pair.Key.name+".anim"))
                    throw new InvalidOperationException("Missing override for "+pair.Key.name);
                if(!pair.Value) continue;
                Validate(pair.Key,pair.Value);
                foreach(var binding in AnimationUtility.GetCurveBindings(pair.Value))
                {
                    var curve=AnimationUtility.GetEditorCurve(pair.Value,binding);
                    if(curve==null || curve.keys.Any(k=>!float.IsFinite(k.time)||!float.IsFinite(k.value)))
                        throw new InvalidOperationException($"Invalid curve {pair.Key.name}: {binding.propertyName}");
                }
            }
            if(entries.Count(e=>e.Value)<114) throw new InvalidOperationException("Player motion map is incomplete.");
            ValidateComboCursor();
            Debug.Log($"Player motion audit: {entries.Count(e=>e.Value)} overrides of {entries.Count} unique clips.");
        }

        static void ValidateComboCursor()
        {
            var library=ScriptableObject.CreateInstance<PlayerComboLibrary>();
            var item=ScriptableObject.CreateInstance<WeaponItem>();
            var steps=Enumerable.Range(0,7).Select(i=>new AnimationClip {name="Step"+i}).ToArray();
            try
            {
                item.isTwoHand=true;
                item.TH_Sword_Light_Attack_01="StableKey";
                var profile=new PlayerComboLibrary.Sequence {itemOpener="StableKey",steps=steps};
                library.sequences=new[]{profile};
                foreach(bool loop in new[]{true,false})
                {
                    profile.loop=loop;
                    Array.Reverse(steps);
                    var route=new PlayerComboLibrary.Route(library,item,false);
                    int cursor=0;
                    foreach(var step in steps)
                    {
                        if(route.State(cursor)!=step.name) throw new InvalidOperationException("Combo order mismatch.");
                        cursor=route.Next(cursor);
                    }
                    if(cursor!=(loop?0:-1)) throw new InvalidOperationException("Combo termination mismatch.");
                }
                library.dualPairs=Enumerable.Range(0,3).Select(i=>new PlayerComboLibrary.DualPair {right=steps[i*2],left=steps[i*2+1]}).ToArray();
                for(int i=0;i<12;++i)
                    if(PlayerComboLibrary.DualState(library,i/2,i%2!=0)!=steps[i%6].name)
                        throw new InvalidOperationException("Dual sequence mismatch.");
            }
            finally { foreach(var step in steps) Object.DestroyImmediate(step); Object.DestroyImmediate(item); Object.DestroyImmediate(library); }
        }
    }
}