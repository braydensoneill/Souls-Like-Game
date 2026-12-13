using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    // Read-only: no scene changes, asset rewrites or Play Mode changes.
    public static class AnimationDiagnostics
    {
        private const string ControllerPath = "Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";

        [MenuItem("Tools/Combat/Validate Animation Setup")]
        public static void ValidateSetup()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) throw new InvalidOperationException("Humanoid controller not found.");
            int failures = 0;
            Action<bool, string> check = (ok, message) =>
            {
                if (ok) return;
                failures++;
                Debug.LogError("Animation audit: " + message, controller);
            };
            var tree = controller.layers[0].stateMachine.states
                .Select(s => s.state).First(s => s.name == "Locomotion").motion as BlendTree;
            check(tree != null && tree.blendType == BlendTreeType.FreeformDirectional2D,
                "Locomotion must use a directional blend tree.");
            if (tree != null)
            {
                check(tree.children.Length == 18, "Expected idle, eight walk, eight run and sprint motions.");
                foreach (var child in tree.children)
                {
                    var clip = child.motion as AnimationClip;
                    check(clip != null, "Missing locomotion clip at " + child.position);
                    if (clip == null) continue;
                    check(clip.isHumanMotion, clip.name + " is not a humanoid clip.");
                    check(clip.isLooping, clip.name + " does not loop.");
                    float radius = child.position.magnitude;
                    check(new[] { 0f, 0.5f, 1f, 2f }.Any(r => Mathf.Abs(radius - r) < 0.001f),
                        clip.name + " is outside the walk/run speed bands.");
                    Vector3 velocity = clip.averageSpeed;
                    Vector2 travel = new Vector2(velocity.x, velocity.z);
                    if (travel.magnitude > 0.1f && radius > 0.1f &&
                        Vector2.Angle(travel, child.position) > 20f)
                        Debug.LogWarning($"Animation audit: {clip.name} root travel {travel} disagrees with blend position {child.position}. Preview its facing/import orientation.", clip);
                }
            }

            check(controller.parameters.Any(p => p.name == "AttackSpeed" && p.type == AnimatorControllerParameterType.Float && p.defaultFloat == 1f),
                "AttackSpeed must default to 1 (including for enemies sharing this controller).");
            var actions = controller.layers.First(l => l.name == "Override").stateMachine.states;
            foreach (var entry in actions)
            {
                var state = entry.state;
                if (!state.name.Contains("_Attack_")) continue;
                check(state.speedParameterActive && state.speedParameter == "AttackSpeed", state.name + " lacks attack-local speed control.");
                var clip = state.motion as AnimationClip;
                check(clip != null, state.name + " has no clip.");
                if (clip == null) continue;
                var events = AnimationUtility.GetAnimationEvents(clip);
                var open = events.FirstOrDefault(e => e.functionName == "OpenDamageCollider");
                var close = events.FirstOrDefault(e => e.functionName == "CloseDamageCollider");
                check(open != null && close != null && close.time > open.time, state.name + " has an invalid hit window.");
                if (events.Length > 0)
                    check(clip.length * 0.08f < events.Min(e => e.time), state.name + " default start trim skips an event.");
            }
            if (failures > 0) throw new InvalidOperationException($"Animation audit: {failures} errors. See Console.");
            Debug.Log("Animation audit passed: imported motions, speed bands, attack events and speed parameters. Visual foot contact still requires Play Mode.", controller);
        }

        [MenuItem("Tools/Combat/Log Live Player Animation")]
        public static void LogLivePlayer()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Enter Play Mode and reproduce the movement, then log the live player.");
                return;
            }
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerLocomotion>();
            if (player == null) return;
            var animator = player.GetComponentInChildren<Animator>();
            var report = new StringBuilder($"Animation snapshot: strafing={player.isStrafing}, velocity={player.rigidbody.linearVelocity}, " +
                $"H={animator.GetFloat("Horizontal"):F3}, V={animator.GetFloat("Vertical"):F3}, " +
                $"global speed={animator.speed:F2}, attack speed={animator.GetFloat("AttackSpeed"):F2}\n");
            for (int layer = 0; layer < animator.layerCount; layer++)
            {
                report.AppendLine($"{animator.GetLayerName(layer)}: transition={animator.IsInTransition(layer)}, weight={animator.GetLayerWeight(layer):F2}");
                foreach (var clip in animator.GetCurrentAnimatorClipInfo(layer))
                    if (clip.weight > 0.01f) report.AppendLine($"  {clip.clip.name}: {clip.weight:F3}");
                if (!animator.IsInTransition(layer)) continue;
                foreach (var clip in animator.GetNextAnimatorClipInfo(layer))
                    if (clip.weight > 0.01f) report.AppendLine($"  next {clip.clip.name}: {clip.weight:F3}");
            }
            Debug.Log(report.ToString(), player);
        }
    }
}