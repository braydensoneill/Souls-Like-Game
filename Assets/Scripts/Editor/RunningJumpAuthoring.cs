using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    // A keyed humanoid animation, not a runtime bone correction or a retimed jump take.
    // The idle clip supplies neutral rest values; all moving body tracks are authored below.
    public static class RunningJumpAuthoring
    {
        public const string ClipPath = "Assets/Data/Animations/Humanoid/Movement/Running Jump Authored.anim";
        private const string ControllerPath = "Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";
        private const float Duration = 0.8f;
        // Push-off, release, gather, apex, extend, contact, absorption.
        // Preserve this optional clip's original timing independently of the active hop.
        private static readonly float[] Times = { 0f, 0.12f, 0.28f, 0.48f, 0.68f, 0.88f, 1f };

        [MenuItem("Tools/Combat/Author Running Jump")]
        public static void BuildAndAssign()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Author animation assets outside Play Mode.");
            var clip = BuildClip();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var states = controller.layers.First(layer => layer.name == "Override").stateMachine.states;
            foreach (string name in new[] { "Jump_Running", "Airborne_Running" })
            {
                var state = states.First(child => child.state.name == name).state;
                state.motion = clip;
                EditorUtility.SetDirty(state);
            }
            AssetDatabase.SaveAssets();
        }

        public static AnimationClip BuildClip()
        {
            var neutral = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                AssetDatabase.GUIDToAssetPath("55f2fab3c865d68459b414446100f823"));
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = "Running Jump Authored", frameRate = 60f };
                AssetDatabase.CreateAsset(clip, ClipPath);
            }
            else
            {
                Undo.RecordObject(clip, "Rebuild authored running jump");
                clip.ClearCurves();
            }

            // Key every muscle so the result never depends on an outgoing run/attack pose.
            // Use Unity's serialized property names (finger bindings differ from
            // HumanTrait display names) so relaxed hands are preserved correctly.
            foreach (var binding in AnimationUtility.GetCurveBindings(neutral))
            {
                if (binding.type != typeof(Animator)) continue;
                var curve = AnimationUtility.GetEditorCurve(neutral, binding);
                Constant(clip, binding.propertyName, curve.Evaluate(0f));
            }

            Key(clip, "Spine Front-Back", -.16f, -.20f, -.17f, -.12f, -.10f, -.15f, -.12f);
            Key(clip, "Chest Front-Back", -.10f, -.10f, -.08f, -.06f, -.06f, -.13f, -.08f);
            foreach (string part in new[] { "Spine", "Chest", "UpperChest" })
            {
                Constant(clip, part + " Left-Right", 0f);
                Constant(clip, part + " Twist Left-Right", 0f);
            }
            Constant(clip, "UpperChest Front-Back", -.02f);

            // Left foot pushes off; AirMirror supplies the right-foot version. Keep
            // the knees in separate lanes instead of the old crossed, kicking silhouette.
            Key(clip, "Left Upper Leg Front-Back", .32f, .12f, -.08f, -.12f, .12f, .30f, .12f);
            Key(clip, "Right Upper Leg Front-Back", .02f, -.13f, -.25f, -.22f, -.02f, .20f, .12f);
            Key(clip, "Left Lower Leg Stretch", .75f, .50f, -.08f, -.18f, .28f, .65f, .40f);
            Key(clip, "Right Lower Leg Stretch", .25f, .02f, -.25f, -.18f, .20f, .62f, .40f);
            Key(clip, "Left Foot Up-Down", -.25f, -.18f, -.08f, -.04f, -.12f, -.20f, -.20f);
            Key(clip, "Right Foot Up-Down", -.12f, -.08f, -.04f, -.04f, -.12f, -.20f, -.20f);
            foreach (string side in new[] { "Left", "Right" })
            {
                Constant(clip, side + " Upper Leg In-Out", .10f);
                Constant(clip, side + " Upper Leg Twist In-Out", 0f);
                Constant(clip, side + " Lower Leg Twist In-Out", 0f);
                Constant(clip, side + " Foot Twist In-Out", 0f);
                Constant(clip, side + " Toes Up-Down", 0f);
                Constant(clip, side + " Shoulder Down-Up", -.12f);
                Constant(clip, side + " Shoulder Front-Back", .10f);
                Key(clip, side + " Arm Down-Up", -.45f, -.42f, -.43f, -.44f, -.45f, -.40f, -.45f);
                Constant(clip, side + " Arm Twist In-Out", .08f);
                Key(clip, side + " Forearm Stretch", -.15f, -.20f, -.28f, -.22f, -.15f, -.05f, -.15f);
            }
            Key(clip, "Left Arm Front-Back", .15f, .25f, .20f, .12f, .10f, .18f, .15f);
            Key(clip, "Right Arm Front-Back", .05f, -.08f, .02f, .10f, .10f, .15f, .15f);

            // In-place by construction. Physics owns the entire trajectory, not just
            // the capsule: no travelling RootT curve can send the mesh ahead again.
            Constant(clip, "RootT.x", 0f);
            Constant(clip, "RootT.y", .9567f);
            Constant(clip, "RootT.z", 0f);
            Constant(clip, "RootQ.x", 0f);
            Constant(clip, "RootQ.y", 0f);
            Constant(clip, "RootQ.z", 0f);
            Constant(clip, "RootQ.w", 1f);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = Duration;
            settings.loopTime = settings.loopBlend = false;
            settings.loopBlendOrientation = true;
            settings.keepOriginalOrientation = true;
            settings.loopBlendPositionXZ = settings.loopBlendPositionY = false;
            settings.keepOriginalPositionXZ = settings.keepOriginalPositionY = true;
            settings.heightFromFeet = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static EditorCurveBinding Binding(string name) => EditorCurveBinding.FloatCurve("", typeof(Animator), name);
        private static void Constant(AnimationClip clip, string name, float value) => Key(clip, name, Enumerable.Repeat(value, Times.Length).ToArray());

        private static void Key(AnimationClip clip, string name, params float[] values)
        {
            if (values.Length != Times.Length) throw new ArgumentException("Every track needs all seven pose keys: " + name);
            var curve = new AnimationCurve(Times.Select((time, i) => new Keyframe(time * Duration, values[i])).ToArray());
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }
            AnimationUtility.SetEditorCurve(clip, Binding(name), curve);
        }
    }
}