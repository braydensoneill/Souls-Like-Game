using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    // Explicit, repeatable asset setup; never rewrites a controller on editor startup.
    public static class AnimationPolishSetup
    {
        private const string ControllerPath = "Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";
        public const string TwoHandedLocomotionLayer = "Two-Handed Locomotion";
        private const string LocomotionFbx = "Assets/Data/Animations/Humanoid/Bundles/Straight_Sword_Anim_1.0_Locomotion.fbx";

        // Mirrors the base directional tree with the authored two-handed gait set.
        // Synced to the base layer: same state, same timing, so blending in/out on
        // equip never resets or desyncs the footfalls. Opt-in (weight 0) for enemies.
        [MenuItem("Tools/Combat/Set Up Two-Handed Locomotion")]
        public static void SetUpTwoHandedLocomotion()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var baseState = controller.layers[0].stateMachine.states.First(s => s.state.name == "Locomotion").state;
            var baseTree = (BlendTree)baseState.motion;
            var clips = AssetDatabase.LoadAllAssetsAtPath(LocomotionFbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview")).ToDictionary(c => c.name);
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Data/Animations/Humanoid/Movement/TH_Idle_01.anim");

            var tree = new BlendTree
            {
                name = "Two-Handed Blend Tree",
                blendType = baseTree.blendType,
                blendParameter = baseTree.blendParameter,
                blendParameterY = baseTree.blendParameterY,
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            var children = baseTree.children.Select(child =>
            {
                Motion motion;
                // The charged left run wraps the normal clip at weight zero.
                string name = child.motion is BlendTree gait && gait.blendParameter == "ChargeGaitWeight"
                    ? gait.children.First(c => c.threshold == 0f).motion.name : child.motion.name;
                if (name.StartsWith("Core_OH_"))
                    motion = clips[name.Replace("Core_OH_", "Core_TH_")];
                else if (name == "Sprint Forward")
                    motion = clips["Core_TH_Sprint_F_01_rootM"];
                else
                    motion = idle != null && idle.isLooping ? idle : child.motion;
                child.motion = motion;
                return child;
            }).ToArray();
            tree.children = children;

            var layers = controller.layers.ToList();
            int index = layers.FindIndex(l => l.name == TwoHandedLocomotionLayer);
            if (index < 0)
            {
                var machine = new AnimatorStateMachine { name = TwoHandedLocomotionLayer, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(machine, controller);
                // Directly above the base gait; Relaxed Locomotion and arm overlays stay above it.
                layers.Insert(1, new AnimatorControllerLayer
                {
                    name = TwoHandedLocomotionLayer, defaultWeight = 0f, stateMachine = machine,
                    blendingMode = AnimatorLayerBlendingMode.Override,
                    syncedLayerIndex = 0, syncedLayerAffectsTiming = false
                });
                controller.layers = layers.ToArray();
                index = 1;
            }
            else
            {
                var old = controller.GetStateEffectiveMotion(baseState, index) as BlendTree;
                if (old != null && old != baseTree && AssetDatabase.GetAssetPath(old) == ControllerPath)
                    Object.DestroyImmediate(old, true);
            }
            // A synced layer does NOT inherit motions; assign every base state explicitly.
            foreach (var child in controller.layers[0].stateMachine.states)
                controller.SetStateEffectiveMotion(child.state, child.state == baseState ? tree : child.state.motion, index);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Combat/Set Up Non-Sprint Jumps")]
        public static void SetUpNonSprintJumps()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var machine = controller.layers.First(layer => layer.name == "Override").stateMachine;
            var hop = CopyJump("Jump2", "Upright Hop");
            var run = hop;
            foreach (string name in new[] { "Jump_Standing", "Airborne_Standing" })
            {
                var state = machine.states.First(child => child.state.name == name).state;
                state.motion = hop;
                EditorUtility.SetDirty(state);
            }

            // Separate states latch style at takeoff and keep long-drop returns in
            // the same style. Never touch Jump, Jump_M, Airborne or Fall (sprint).
            string[] names = { "Jump", "Airborne", "Fall" };
            foreach (string prefix in names)
            {
                var existing = machine.states.FirstOrDefault(child => child.state.name == prefix + "_Running").state;
                if (existing != null)
                {
                    if (prefix != "Fall") { existing.motion = run; EditorUtility.SetDirty(existing); }
                    existing.mirrorParameterActive = false;
                    existing.mirror = false;
                    EditorUtility.SetDirty(existing);
                    continue;
                }
                var source = machine.states.First(child => child.state.name == prefix + "_Standing").state;
                var state = machine.AddState(prefix + "_Running");
                state.motion = prefix == "Fall" ? source.motion : run;
                state.speed = source.speed;
                state.writeDefaultValues = source.writeDefaultValues;
                state.timeParameterActive = source.timeParameterActive;
                state.timeParameter = source.timeParameter;
                state.mirrorParameterActive = false;
                state.mirrorParameter = "AirMirror";
            }
            foreach (string prefix in names)
            {
                var source = machine.states.First(child => child.state.name == prefix + "_Standing").state;
                var state = machine.states.First(child => child.state.name == prefix + "_Running").state;
                if (state.transitions.Length != 0) continue;
                foreach (var original in source.transitions)
                {
                    string destination = original.destinationState.name.Replace("_Standing", "_Running");
                    var transition = state.AddTransition(machine.states.First(child => child.state.name == destination).state);
                    transition.hasExitTime = original.hasExitTime;
                    transition.exitTime = original.exitTime;
                    transition.hasFixedDuration = original.hasFixedDuration;
                    transition.duration = original.duration;
                    transition.offset = original.offset;
                    transition.conditions = original.conditions;
                }
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        private static AnimationClip CopyJump(string sourceName, string name)
        {
            string path = "Assets/Data/Animations/Humanoid/Movement/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip != null) return clip;
            var source = AssetDatabase.LoadAllAssetsAtPath("Assets/Data/Animations/Humanoid/Bundles/" + sourceName + ".fbx")
                .OfType<AnimationClip>().First(candidate => !candidate.name.StartsWith("__preview"));
            clip = Object.Instantiate(source);
            clip.name = name;
            clip.hideFlags = HideFlags.None;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            settings.loopBlend = false;
            settings.loopBlendOrientation = true;
            settings.keepOriginalOrientation = true;
            // This running take travels several metres. Baking XZ into the pose
            // sends the mesh ahead of the physics capsule and snaps it back on exit.
            // Extract it instead: OnAnimatorMove intentionally ignores root travel in flight.
            settings.loopBlendPositionXZ = sourceName != "Jump Run";
            settings.keepOriginalPositionXZ = false;
            settings.loopBlendPositionY = false;
            settings.keepOriginalPositionY = true;
            settings.heightFromFeet = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }
    }
}