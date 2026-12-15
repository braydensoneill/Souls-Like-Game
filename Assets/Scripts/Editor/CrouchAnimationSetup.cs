using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    public static class CrouchAnimationSetup
    {
        public const string MovementPath = "Assets/Data/Animations/Humanoid/Movement/";
        private const string MeleePath = "Assets/Data/Animations/Humanoid/Attacks/Melee/";
        public const string BlockPath = MeleePath + "TH_Block_Humanoid.anim";
        public const string ReactPath = MeleePath + "TH_Block_React_Humanoid.anim";
        private const string ControllerPath = "Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";

        [MenuItem("Tools/Combat/Convert Added Movement Clips")]
        public static void ConvertClips()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Convert clips outside Play Mode.");
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerManager>();
            if (player == null) throw new InvalidOperationException("Open a player scene first.");
            var rig = player.GetComponentInChildren<Animator>();
            foreach (string name in new[] { "Crouch_Idle", "Crouch_Walk_Forward", "Crouch_Strafe_Left", "Crouch_Strafe_Right" })
                Convert(rig, MovementPath + name + ".anim", MovementPath + name + "_Humanoid.anim", name);
            ConvertBlocks(rig);
            var forward = AssetDatabase.LoadAssetAtPath<AnimationClip>(MovementPath + "Crouch_Walk_Forward_Humanoid.anim");
            var backward = AssetDatabase.LoadAssetAtPath<AnimationClip>(MovementPath + "Crouch_Walk_Backward.anim");
            if (backward == null)
            {
                backward = UnityEngine.Object.Instantiate(forward);
                backward.name = "Crouch_Walk_Backward";
                AssetDatabase.CreateAsset(backward, MovementPath + "Crouch_Walk_Backward.anim");
            }
            else
            {
                EditorUtility.CopySerialized(forward, backward);
                backward.name = "Crouch_Walk_Backward";
                EditorUtility.SetDirty(backward);
            }
            AssetDatabase.SaveAssets();
        }

        public static void ConvertBlocks(Animator rig)
        {
            Convert(rig, MeleePath + "TH_Block.anim", BlockPath, "TH_Block");
            Convert(rig, MeleePath + "TH_Block_React.anim", ReactPath, "TH_Block_React", false);
        }

        private static void Convert(Animator original, string sourcePath, string destination, string name, bool loop = true)
        {
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(sourcePath);
            if (source == null) throw new InvalidOperationException("Missing clip: " + sourcePath);
            // These exports use the original Mixamo bone axes (legs point down
            // their local +Y), not Art_Player's flattened bind-pose axes (-Y).
            var donor = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Data/Animations/Humanoid/Bundles/Block_Shield_Left.fbx");
            var go = UnityEngine.Object.Instantiate(donor);
            var target = UnityEngine.Object.Instantiate(original.gameObject);
            go.hideFlags = HideFlags.HideAndDontSave;
            target.hideFlags = HideFlags.HideAndDontSave;
            HumanPoseHandler poseHandler = null;
            HumanPoseHandler targetHandler = null;
            try
            {
                foreach (var script in target.GetComponentsInChildren<MonoBehaviour>()) UnityEngine.Object.DestroyImmediate(script);
                foreach (var joint in target.GetComponentsInChildren<Joint>()) UnityEngine.Object.DestroyImmediate(joint);
                foreach (var body in target.GetComponentsInChildren<Rigidbody>()) UnityEngine.Object.DestroyImmediate(body);
                target.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var targetAnimator = target.GetComponent<Animator>();
                targetAnimator.runtimeAnimatorController = null; targetAnimator.enabled = false;
                targetHandler = new HumanPoseHandler(targetAnimator.avatar, target.transform);
                foreach (var script in go.GetComponentsInChildren<MonoBehaviour>()) UnityEngine.Object.DestroyImmediate(script);
                foreach (var joint in go.GetComponentsInChildren<Joint>()) UnityEngine.Object.DestroyImmediate(joint);
                foreach (var body in go.GetComponentsInChildren<Rigidbody>()) UnityEngine.Object.DestroyImmediate(body);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animator = go.GetComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.enabled = false;
                var transforms = go.GetComponentsInChildren<Transform>();
                var positions = transforms.Select(t => t.localPosition).ToArray();
                var rotations = transforms.Select(t => t.localRotation).ToArray();
                var scales = transforms.Select(t => t.localScale).ToArray();
                Action reset = () =>
                {
                    for (int i = 0; i < transforms.Length; i++)
                    {
                        transforms[i].localPosition = positions[i];
                        transforms[i].localRotation = rotations[i];
                        transforms[i].localScale = scales[i];
                    }
                };
                var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath("55f2fab3c865d68459b414446100f823"));
                idle.SampleAnimation(target, 0f);
                var leftFoot = targetAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rightFoot = targetAnimator.GetBoneTransform(HumanBodyBones.RightFoot);
                float footHeight = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                reset();
                foreach (var binding in AnimationUtility.GetCurveBindings(source))
                    if (!string.IsNullOrEmpty(binding.path) && go.transform.Find(binding.path) == null)
                        throw new InvalidOperationException(source.name + " has an unmapped bone: " + binding.path);
                // SampleAnimation on a non-humanoid clip and a Humanoid Animator
                // silently gives the reference pose. Evaluate the exported transform
                // bindings explicitly before extracting muscles from that skeleton.
                var samplers = AnimationUtility.GetCurveBindings(source).GroupBy(b => b.path)
                    .Select(g => new TransformSampler(go.transform.Find(g.Key),
                        g.ToDictionary(b => b.propertyName, b => AnimationUtility.GetEditorCurve(source, b)))).ToArray();

                poseHandler = new HumanPoseHandler(animator.avatar, go.transform);
                int count = Mathf.Max(2, Mathf.CeilToInt(source.length * 60f) + 1);
                var channels = new float[HumanTrait.MuscleCount + 7][];
                for (int c = 0; c < channels.Length; c++) channels[c] = new float[count];
                var pose = new HumanPose();
                Quaternion previous = Quaternion.identity;
                for (int frame = 0; frame < count; frame++)
                {
                    reset();
                    float time = source.length * frame / (count - 1);
                    foreach (var sampler in samplers) sampler.Sample(time);
                    poseHandler.GetHumanPose(ref pose);
                    // Raw exports may contain source-rig bone translations. Reapply
                    // muscles to the target proportions, then pin the supporting foot.
                    targetHandler.SetHumanPose(ref pose);
                    float correction = footHeight - Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                    pose.bodyPosition.y += correction / targetAnimator.humanScale;
                    for (int c = 0; c < HumanTrait.MuscleCount; c++) channels[c][frame] = pose.muscles[c];
                    int root = HumanTrait.MuscleCount;
                    channels[root][frame] = 0f;
                    channels[root + 1][frame] = pose.bodyPosition.y;
                    channels[root + 2][frame] = 0f;
                    Quaternion q = pose.bodyRotation;
                    if (frame > 0 && Quaternion.Dot(previous, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    channels[root + 3][frame] = q.x; channels[root + 4][frame] = q.y;
                    channels[root + 5][frame] = q.z; channels[root + 6][frame] = q.w;
                    previous = q;
                }
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(destination);
                bool create = clip == null;
                if (create) clip = new AnimationClip(); else Undo.RecordObject(clip, "Convert " + name);
                clip.ClearCurves(); clip.name = name + "_Humanoid"; clip.frameRate = 60f;
                string[] rootNames = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
                for (int c = 0; c < channels.Length; c++)
                {
                    string property = c < HumanTrait.MuscleCount ? MuscleProperty(HumanTrait.MuscleName[c]) : rootNames[c - HumanTrait.MuscleCount];
                    float[] values = channels[c];
                    if (loop) values[count - 1] = values[0];
                    bool constant = values.Max() - values.Min() < 0.0001f;
                    var keys = constant ? new[] { new Keyframe(0, values[0]), new Keyframe(source.length, values[0]) }
                        : values.Select((v, i) => new Keyframe(source.length * i / (count - 1), v)).ToArray();
                    var curve = new AnimationCurve(keys);
                    for (int k = 0; k < curve.length; k++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(curve, k, AnimationUtility.TangentMode.ClampedAuto);
                        AnimationUtility.SetKeyRightTangentMode(curve, k, AnimationUtility.TangentMode.ClampedAuto);
                    }
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property), curve);
                }
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.startTime = 0; settings.stopTime = source.length; settings.loopTime = loop; settings.loopBlend = loop;
                settings.loopBlendOrientation = true; settings.keepOriginalOrientation = true;
                settings.loopBlendPositionXZ = false; settings.keepOriginalPositionXZ = true;
                settings.loopBlendPositionY = true; settings.keepOriginalPositionY = true; settings.heightFromFeet = false;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
                if (create) AssetDatabase.CreateAsset(clip, destination); else EditorUtility.SetDirty(clip);
            }
            finally
            {
                poseHandler?.Dispose(); targetHandler?.Dispose();
                UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static string MuscleProperty(string muscle)
        {
            foreach (string side in new[] { "Left", "Right" })
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                {
                    string prefix = side + " " + finger + " ";
                    if (muscle.StartsWith(prefix)) return side + "Hand." + finger + "." + muscle.Substring(prefix.Length);
                }
            return muscle;
        }

        private sealed class TransformSampler
        {
            private readonly Transform bone;
            private readonly Dictionary<string, AnimationCurve> curves;
            public TransformSampler(Transform bone, Dictionary<string, AnimationCurve> curves)
            { this.bone = bone; this.curves = curves; }
            private float Read(string name, float time, float fallback)
                => curves.TryGetValue(name, out var curve) ? curve.Evaluate(time) : fallback;
            public void Sample(float time)
            {
                Vector3 p = bone.localPosition, s = bone.localScale; Quaternion q = bone.localRotation;
                bone.localPosition = new Vector3(Read("m_LocalPosition.x", time, p.x), Read("m_LocalPosition.y", time, p.y), Read("m_LocalPosition.z", time, p.z));
                bone.localScale = new Vector3(Read("m_LocalScale.x", time, s.x), Read("m_LocalScale.y", time, s.y), Read("m_LocalScale.z", time, s.z));
                bone.localRotation = new Quaternion(Read("m_LocalRotation.x", time, q.x), Read("m_LocalRotation.y", time, q.y),
                    Read("m_LocalRotation.z", time, q.z), Read("m_LocalRotation.w", time, q.w)).normalized;
            }
        }

        [MenuItem("Tools/Combat/Set Up Crouch Locomotion")]
        public static void SetUp()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Set up animation assets outside Play Mode.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            foreach (string parameter in new[] { "CrouchHorizontal", "CrouchVertical", "CrouchStride", "CrouchAmount" })
                if (!controller.parameters.Any(p => p.name == parameter)) controller.AddParameter(parameter, AnimatorControllerParameterType.Float);
            var layers = controller.layers.ToList();
            int index = layers.FindIndex(l => l.name == "Crouch Locomotion");
            if (index < 0)
            {
                var machine = new AnimatorStateMachine { name = "Crouch Locomotion", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(machine, controller);
                var tree = new BlendTree { name = "Crouch Directional", blendType = BlendTreeType.FreeformDirectional2D,
                    blendParameter = "CrouchHorizontal", blendParameterY = "CrouchVertical", useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(tree, controller);
                string[] clips = { "Crouch_Idle_Humanoid", "Crouch_Walk_Forward_Humanoid", "Crouch_Walk_Backward", "Crouch_Strafe_Left_Humanoid", "Crouch_Strafe_Right_Humanoid" };
                Vector2[] positions = { Vector2.zero, Vector2.up, Vector2.down, Vector2.left, Vector2.right };
                tree.children = clips.Select((clip, i) => new ChildMotion {
                    motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(MovementPath + clip + ".anim"), position = positions[i], timeScale = i == 2 ? -1f : 1f
                }).ToArray();
                if (tree.children.Any(c => c.motion == null)) throw new InvalidOperationException("Convert crouch clips first.");
                var state = machine.AddState("Locomotion"); state.motion = tree; machine.defaultState = state;
                layers.Insert(layers.FindIndex(l => l.name == "Ready Arms"), new AnimatorControllerLayer {
                    name = "Crouch Locomotion", stateMachine = machine, defaultWeight = 0, syncedLayerIndex = -1, blendingMode = AnimatorLayerBlendingMode.Override
                });
                controller.layers = layers.ToArray();
            }
            // Runtime matches the gait's playback rate to the real crouch speed.
            if (!controller.parameters.Any(p => p.name == "CrouchPlaybackSpeed"))
                controller.AddParameter(new AnimatorControllerParameter { name = "CrouchPlaybackSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var locomotion = controller.layers.First(l => l.name == "Crouch Locomotion").stateMachine.defaultState;
            ConfigureUpperStride(controller, locomotion);
            locomotion.speedParameter = "CrouchPlaybackSpeed";
            locomotion.speedParameterActive = true;
            EditorUtility.SetDirty(locomotion);
            EditorUtility.SetDirty(controller);
            GuardPresentationSetup.Configure();
        }

        private static void ConfigureUpperStride(AnimatorController controller, AnimatorState locomotion)
        {
            const string masks = "Assets/Data/Animations/Controllers and Masks/Masks/";
            const string upperName = "Crouch Upper Body";
            var legs = AssetDatabase.LoadAssetAtPath<AvatarMask>(masks + "Crouch Legs.mask");
            var upper = AssetDatabase.LoadAssetAtPath<AvatarMask>(masks + upperName + ".mask");
            if (legs == null || upper == null) throw new InvalidOperationException("Missing crouch avatar masks.");

            var layers = controller.layers.ToList();
            int source = layers.FindIndex(l => l.name == "Crouch Locomotion");
            layers[source].avatarMask = legs;
            int index = layers.FindIndex(l => l.name == upperName);
            if (index < 0)
            {
                var machine = new AnimatorStateMachine { name = upperName, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(machine, controller);
                index = source + 1;
                layers.Insert(index, new AnimatorControllerLayer { name = upperName, stateMachine = machine, defaultWeight = 0f });
            }
            layers[index].avatarMask = upper;
            layers[index].syncedLayerIndex = source;
            layers[index].syncedLayerAffectsTiming = false;
            controller.layers = layers.ToArray();

            var tree = controller.GetStateEffectiveMotion(locomotion, index) as BlendTree;
            if (tree == null || tree == locomotion.motion)
            {
                tree = new BlendTree { name = "Crouch Upper Stride" };
                AssetDatabase.AddObjectToAsset(tree, controller);
            }
            var direction = tree.children.Select(c => c.motion).OfType<BlendTree>().FirstOrDefault();
            if (direction == null)
            {
                direction = new BlendTree { name = "Crouch Upper Direction" };
                AssetDatabase.AddObjectToAsset(direction, controller);
            }
            var column = ((BlendTree)locomotion.motion).children.Where(c => c.position.x == 0f)
                .OrderBy(c => c.position.y).Select(c => { c.threshold = c.position.y; return c; }).ToArray();
            direction.blendType = BlendTreeType.Simple1D;
            direction.blendParameter = "CrouchStride";
            direction.useAutomaticThresholds = false;
            direction.children = column.Where(c => c.threshold != 0f).ToArray();
            EditorUtility.SetDirty(direction);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "CrouchAmount";
            tree.useAutomaticThresholds = false;
            tree.children = new[] { column.Single(c => c.threshold == 0f),
                new ChildMotion { motion = direction, threshold = 1f, timeScale = 1f } };
            controller.SetStateEffectiveMotion(locomotion, tree, index);
            EditorUtility.SetDirty(tree);
        }
    }
}