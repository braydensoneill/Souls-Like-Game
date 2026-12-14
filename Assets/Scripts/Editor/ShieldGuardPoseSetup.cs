using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    // Bakes an upright raised-shield guard for each hand. The imported shield blocks
    // are authored for a deep, turned lunge; applied arm-only to an upright body
    // they hold the shield low and angled across the chest. These clips keep the
    // authored grip but solve the arm so the shield is centred in front of the
    // chest, planks vertical and facing forward. Body/legs stay with locomotion.
    public static class ShieldGuardPoseSetup
    {
        private const string ControllerPath = "Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";
        private const string ShieldFolder = "Assets/Data/Animations/Humanoid/Attacks/Shield/";
        private const string ShieldItemPath = "Assets/Data/Items/Weapons/Melee/Wooden_Shield/Item_Weapon_Melee_Wooden_Shield.asset";
        private const string IdleGuid = "55f2fab3c865d68459b414446100f823";

        // Character space (metres, +Z forward), matching PlayerAnimatorHandler's runtime
        // placement over a standing idle: rim at eye level, left of centre for the left hand.
        private static readonly Vector3 LeftShieldCenter = new Vector3(-0.06f, 1.21f, 0.40f);
        private const float ShieldBackTilt = 6f;

        public static string RaisedClipPath(bool isLeft) => ShieldFolder + "Block_Shield_" + (isLeft ? "Left" : "Right") + "_Raised.anim";

        [MenuItem("Tools/Combat/Bake Raised Shield Guards")]
        public static string Bake()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Bake shield guards outside Play Mode.");
            string report = BakeSide(true) + "\n" + BakeSide(false);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            foreach (bool isLeft in new[] { true, false })
            {
                var layer = controller.layers.First(l => l.name == (isLeft ? "Guard Left" : "Guard Right"));
                var state = layer.stateMachine.states.First(s => s.state.name == "Shield").state;
                state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(RaisedClipPath(isLeft));
                state.mirror = false;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return report;
        }

        private static string BakeSide(bool isLeft)
        {
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerManager>();
            if (player == null) throw new InvalidOperationException("Open a scene containing the player.");
            var source = player.GetComponentInChildren<Animator>();
            var holder = new GameObject("Shield guard bake") { hideFlags = HideFlags.HideAndDontSave };
            holder.SetActive(false); // Never wake gameplay scripts on the copy.
            HumanPoseHandler handler = null;
            GameObject go = null;
            try
            {
                go = UnityEngine.Object.Instantiate(source.gameObject, holder.transform);
                var slot = go.GetComponentsInChildren<WeaponHolderSlot>(true).First(s => isLeft ? s.isLeftHandSlot : s.isRightHandSlot);
                Transform mount = slot.parentOverride != null ? slot.parentOverride : slot.transform;
                foreach (var script in go.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
                foreach (var joint in go.GetComponentsInChildren<Joint>(true)) UnityEngine.Object.DestroyImmediate(joint);
                foreach (var body in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(body);
                go.transform.SetParent(null, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animator = go.GetComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.enabled = false;

                // Mount exactly like WeaponHolderSlot.LoadWeaponModel.
                var item = AssetDatabase.LoadAssetAtPath<WeaponItem>(ShieldItemPath);
                var model = UnityEngine.Object.Instantiate(item.modelPrefab, mount).transform;
                model.localPosition = isLeft ? item.leftHandPositionOffset : Vector3.zero;
                model.localRotation = isLeft ? Quaternion.Euler(item.leftHandRotationOffset) : Quaternion.identity;
                model.localScale = Vector3.one;
                Transform face = PlayerAnimatorHandler.ShieldFace(model.gameObject);

                handler = new HumanPoseHandler(animator.avatar, go.transform);
                var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(IdleGuid));
                var block = AssetDatabase.LoadAssetAtPath<AnimationClip>(ShieldFolder + "Block_Shield_" + (isLeft ? "Left" : "Right") + ".anim");
                var pose = new HumanPose();
                var grip = new HumanPose();
                idle.SampleAnimation(go, 0f);
                handler.GetHumanPose(ref pose);
                block.SampleAnimation(go, block.length * 0.5f);
                handler.GetHumanPose(ref grip);
                for (int m = 0; m < HumanTrait.MuscleCount; m++)
                    if (IsArmMuscle(m, isLeft)) pose.muscles[m] = grip.muscles[m];
                handler.SetHumanPose(ref pose);

                var upper = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var lower = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                float side = isLeft ? 1f : -1f;
                Vector3 center = new Vector3(LeftShieldCenter.x * side, LeftShieldCenter.y, LeftShieldCenter.z);
                // Shield face: +Z is the boss/outer face, +Y runs along the planks.
                Quaternion shieldRotation = Quaternion.AngleAxis(-ShieldBackTilt, Vector3.right) * Quaternion.LookRotation(Vector3.forward, Vector3.up);
                // Elbow drops down and out to the shield side.
                Vector3 pole = new Vector3(-0.8f * side, -1f, -0.2f);

                for (int iteration = 0; iteration < 8; iteration++)
                {
                    Quaternion handRotation = shieldRotation * Quaternion.Inverse(face.rotation) * hand.rotation;
                    Vector3 offset = Quaternion.Inverse(hand.rotation) * (face.position - hand.position);
                    SolveTwoBone(upper, lower, hand, center - handRotation * offset, pole);
                    hand.rotation = handRotation;
                    // Round-trip through muscle space so limits are respected and the
                    // next iteration corrects whatever they clamped.
                    handler.GetHumanPose(ref pose);
                    handler.SetHumanPose(ref pose);
                }

                float positionError = Vector3.Distance(face.position, center);
                float facingError = Vector3.Angle(face.forward, shieldRotation * Vector3.forward);
                float uprightError = Vector3.Angle(face.up, shieldRotation * Vector3.up);
                WriteClip(RaisedClipPath(isLeft), "Block_Shield_" + (isLeft ? "Left" : "Right") + "_Raised", pose);
                return (isLeft ? "Left" : "Right") + " raised shield: centre error " + positionError.ToString("F3") +
                    "m, facing error " + facingError.ToString("F1") + "°, upright error " + uprightError.ToString("F1") + "°";
            }
            finally
            {
                handler?.Dispose();
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        private static bool IsArmMuscle(int muscle, bool isLeft)
        {
            var bone = (HumanBodyBones)HumanTrait.BoneFromMuscle(muscle);
            if (isLeft)
                return bone == HumanBodyBones.LeftShoulder || bone == HumanBodyBones.LeftUpperArm ||
                    bone == HumanBodyBones.LeftLowerArm || bone == HumanBodyBones.LeftHand ||
                    (bone >= HumanBodyBones.LeftThumbProximal && bone <= HumanBodyBones.LeftLittleDistal);
            return bone == HumanBodyBones.RightShoulder || bone == HumanBodyBones.RightUpperArm ||
                bone == HumanBodyBones.RightLowerArm || bone == HumanBodyBones.RightHand ||
                (bone >= HumanBodyBones.RightThumbProximal && bone <= HumanBodyBones.RightLittleDistal);
        }

        private static void SolveTwoBone(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole)
        {
            Vector3 shoulder = upper.position;
            float a = Vector3.Distance(shoulder, lower.position);
            float b = Vector3.Distance(lower.position, hand.position);
            Vector3 toTarget = target - shoulder;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
            Vector3 u = toTarget.normalized;
            float along = (a * a - b * b + d * d) / (2f * d);
            float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(pole, u).normalized;
            Vector3 elbow = shoulder + u * along + bend * height;
            upper.rotation = Quaternion.FromToRotation(lower.position - shoulder, elbow - shoulder) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, shoulder + u * d - lower.position) * lower.rotation;
        }

        private static void WriteClip(string path, string name, HumanPose pose)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool create = clip == null;
            if (create) clip = new AnimationClip();
            clip.ClearCurves();
            clip.name = name;
            clip.frameRate = 60f;
            for (int m = 0; m < HumanTrait.MuscleCount; m++)
                SetConstant(clip, MuscleProperty(HumanTrait.MuscleName[m]), pose.muscles[m]);
            SetConstant(clip, "RootT.x", pose.bodyPosition.x);
            SetConstant(clip, "RootT.y", pose.bodyPosition.y);
            SetConstant(clip, "RootT.z", pose.bodyPosition.z);
            SetConstant(clip, "RootQ.x", pose.bodyRotation.x);
            SetConstant(clip, "RootQ.y", pose.bodyRotation.y);
            SetConstant(clip, "RootQ.z", pose.bodyRotation.z);
            SetConstant(clip, "RootQ.w", pose.bodyRotation.w);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.keepOriginalOrientation = settings.keepOriginalPositionY = settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (create) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
        }

        private static void SetConstant(AnimationClip clip, string property, float value)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property),
                new AnimationCurve(new Keyframe(0f, value), new Keyframe(1f, value)));
        }

        private static string MuscleProperty(string muscle)
        {
            foreach (string handSide in new[] { "Left", "Right" })
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                {
                    string prefix = handSide + " " + finger + " ";
                    if (muscle.StartsWith(prefix)) return handSide + "Hand." + finger + "." + muscle.Substring(prefix.Length);
                }
            return muscle;
        }
    }
}
