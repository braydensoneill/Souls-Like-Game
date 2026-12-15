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

        [MenuItem("Tools/Combat/Validate Player Startup")]
        public static void ValidatePlayerStartup()
        {
            var players = UnityEngine.Object.FindObjectsByType<PlayerManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (players.Length == 0) throw new InvalidOperationException("Open a scene containing the player first.");
            foreach (var player in players)
            {
                var input = player.GetComponent<InputManager>();
                var motor = player.GetComponent<PlayerLocomotion>();
                if (!player.enabled || input == null || !input.enabled || motor == null || !motor.enabled)
                    throw new InvalidOperationException("Player startup requires enabled PlayerManager, InputManager and PlayerLocomotion components. " +
                        "A disabled manager leaves gravity active without ground correction; check scene prefab overrides.");
                if (Application.isPlaying && (motor.myTransform == null || motor.playerAnimatorHandler == null || motor.playerAnimatorHandler.animator == null))
                    throw new InvalidOperationException("Player startup has not initialized its locomotion/Animator references yet.");
            }
            Debug.Log("Player startup audit passed: active player controllers and input are enabled.");
        }

        [MenuItem("Tools/Combat/Validate Animation Setup")]
        public static void ValidateSetup()
        {
            if (UnityEngine.Object.FindAnyObjectByType<PlayerManager>() != null)
                ValidatePlayerStartup();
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
                    var motions = child.motion is BlendTree gait ? gait.children : new[] { child };
                    check(motions.Length > 0, "Empty locomotion tree at " + child.position);
                    foreach (var motion in motions) ValidateGait(motion, child.position);
                }

                void ValidateGait(ChildMotion motion, Vector2 position)
                {
                    var clip = motion.motion as AnimationClip;
                    check(clip != null, "Missing locomotion clip at " + position);
                    if (clip == null) return;
                    check(clip.isHumanMotion, clip.name + " is not a humanoid clip.");
                    check(clip.isLooping, clip.name + " does not loop.");
                    float radius = position.magnitude;
                    check(new[] { 0f, 0.5f, 1f, 2f }.Any(r => Mathf.Abs(radius - r) < 0.001f),
                        clip.name + " is outside the walk/run speed bands.");
                    Vector3 velocity = clip.averageSpeed;
                    Vector2 travel = new Vector2(motion.mirror ? -velocity.x : velocity.x, velocity.z);
                    if (travel.magnitude > 0.1f && radius > 0.1f &&
                        Vector2.Angle(travel, position) > 20f)
                        Debug.LogWarning($"Animation audit: {clip.name} root travel {travel} disagrees with blend position {position}. Preview its facing/import orientation.", clip);
                }
            }

            check(controller.parameters.Any(p => p.name == "AttackSpeed" && p.type == AnimatorControllerParameterType.Float && p.defaultFloat == 1f),
                "AttackSpeed must default to 1 (including for enemies sharing this controller).");
            var actions = controller.layers.First(l => l.name == "Override").stateMachine.states;
            foreach (var entry in actions)
            {
                var state = entry.state;
                if (!state.name.Contains("_Attack_") && !state.name.StartsWith("DW_Right") && !state.name.StartsWith("DW_Left") &&
                    !state.name.StartsWith("SP_Light_") && state.name != "SP_Heavy") continue;
                check(state.speedParameterActive && state.speedParameter == "AttackSpeed", state.name + " lacks attack-local speed control.");
                var clip = state.motion as AnimationClip;
                check(clip != null, state.name + " has no clip.");
                if (clip == null) continue;
                var events = AnimationUtility.GetAnimationEvents(clip);
                var open = events.FirstOrDefault(e => e.functionName == "OpenDamageCollider");
                var close = events.FirstOrDefault(e => e.functionName == "CloseDamageCollider");
                check(open != null && close != null && close.time > open.time, state.name + " has an invalid hit window.");
                if (events.Length > 0)
                {
                    float firstEvent = events.Min(e => e.time);
                    float trim = AttackAnimationRules.TrimStartSeconds(0.15f, clip.length, firstEvent, clip.frameRate, 0.07f, 1.5f);
                    check(trim < firstEvent, state.name + " default start trim skips an event.");
                    check((firstEvent - trim) / 1.5f >= 0.07f, state.name + " hits before its entry blend completes.");
                }
            }
            string[] presentationLayers = { "Relaxed Locomotion", "Ready Arms", "Equipment Right", "Equipment Left" };
            int overrideIndex = Array.FindIndex(controller.layers, l => l.name == "Override");
            foreach (string layerName in presentationLayers)
            {
                int index = Array.FindIndex(controller.layers, l => l.name == layerName);
                check(index >= 0 && index < overrideIndex, layerName + " must be below full-body actions.");
                if (index < 0) continue;
                var layer = controller.layers[index];
                check(layer.defaultWeight == 0f, layerName + " must be opt-in for the player, not alter enemies.");
                bool travel = layerName == "Relaxed Locomotion";
                check(travel ? layer.avatarMask == null : layer.avatarMask != null,
                    travel ? "Relaxed travel must keep arms, torso and legs together." : layerName + " has no arm mask.");
                if (layer.avatarMask != null)
                    foreach (var part in new[] { AvatarMaskBodyPart.Root, AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head,
                        AvatarMaskBodyPart.LeftLeg, AvatarMaskBodyPart.RightLeg, AvatarMaskBodyPart.LeftFootIK, AvatarMaskBodyPart.RightFootIK })
                        check(!layer.avatarMask.GetHumanoidBodyPartActive(part), layerName + " must not animate " + part);
                foreach (var entry in layer.stateMachine.states)
                {
                    check(entry.state.motion != null, layerName + "/" + entry.state.name + " has no motion.");
                    if (travel && entry.state.motion is BlendTree travelTree)
                    {
                        check(!entry.state.timeParameterActive, "Travel clips must play normally, not use a manually sampled clock.");
                        check(travelTree.children.Length == 4, "Expected idle, walk, run and sprint travel clips.");
                        foreach (var child in travelTree.children)
                        {
                            var travelClip = child.motion as AnimationClip;
                            check(travelClip != null && travelClip.isHumanMotion && travelClip.isLooping,
                                "Every travel gait must be an imported looping humanoid clip.");
                        }
                    }
                    if (!(entry.state.motion is AnimationClip clip)) continue;
                    check(clip.isHumanMotion, clip.name + " must import as Humanoid.");
                    if (layerName.StartsWith("Equipment"))
                    {
                        check(!clip.isLooping, clip.name + " must be a one-shot reach.");
                        check(AnimationUtility.GetAnimationEvents(clip).Length == 0, clip.name + " must not fire gameplay events.");
                    }
                    else check(clip.isLooping, clip.name + " must be a looping ready pose.");
                }
            }
            int legsIndex = Array.FindIndex(controller.layers, l => l.name == "Attack Locomotion");
            check(legsIndex < 0, "Planted attacks must not have a walking-leg override layer.");
            check(controller.layers[overrideIndex].avatarMask == null, "Attacks, jumps and rolls must remain full-body.");
            foreach (string guardName in new[] { "Guard Right", "Guard Left", "Guard Two-Handed" })
            {
                int guardIndex = Array.FindIndex(controller.layers, l => l.name == guardName);
                check(guardIndex >= 0 && guardIndex < overrideIndex, guardName + " must be below full-body actions.");
                if (guardIndex < 0) continue;
                var guard = controller.layers[guardIndex];
                check(guard.avatarMask != null && guard.defaultWeight == 0f, guardName + " must be a masked player-only overlay.");
                foreach (var entry in guard.stateMachine.states)
                {
                    var guardClip = entry.state.motion as AnimationClip;
                    check(guardClip != null && guardClip.isHumanMotion && AnimationUtility.GetAnimationEvents(guardClip).Length == 0,
                        guardName + " must use a humanoid guard clip without gameplay events.");
                }
            }
            int chargeIndex = Array.FindIndex(controller.layers, l => l.name == "Heavy Charge");
            check(chargeIndex >= 0 && chargeIndex < overrideIndex, "Charge preview must stay below full-body actions.");
            if (chargeIndex >= 0)
            {
                var charge = controller.layers[chargeIndex];
                check(charge.defaultWeight == 0f && charge.avatarMask != null, "Charge preview must be masked and player opt-in.");
                foreach (var entry in charge.stateMachine.states)
                {
                    var preview = entry.state.motion as AnimationClip;
                    check(preview != null && AnimationUtility.GetAnimationEvents(preview).Length == 0,
                        "Charge preview must never fire damage/stamina/combo events.");
                    if (entry.state.name == "SP_Charge")
                    {
                        check(preview != null && preview.name == "SP_Charge" && preview.isHumanMotion && entry.state.timeParameterActive,
                            "Spear anticipation requires a timed Humanoid pose.");
                        continue;
                    }
                    check(preview != null && preview.name == ChargeAnimationRules.PreviewClipName,
                        "Charge preview must use the light attack anticipation, not the heavy wind-up.");
                    if (preview != null)
                    {
                        var source = actions.Select(s => s.state).First(s => s.name == ChargeAnimationRules.PreviewSourceAttackName).motion as AnimationClip;
                        foreach (string muscle in new[] { "Right Arm Down-Up", "Right Arm Front-Back", "Spine Front-Back" })
                        {
                            var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), muscle);
                            var expected = AnimationUtility.GetEditorCurve(source, binding);
                            var actual = AnimationUtility.GetEditorCurve(preview, binding);
                            check(expected != null && actual != null &&
                                Mathf.Abs(expected.Evaluate(ChargeAnimationRules.ReadyPoseSeconds) - actual.Evaluate(ChargeAnimationRules.ReadyPoseSeconds)) < 0.0001f,
                                "Charge preview does not match the light attack's " + muscle + " curve.");
                        }
                    }
                    check(entry.state.timeParameterActive && entry.state.timeParameter == "ChargePoseTime",
                        "Charge pose must follow the hold timer, not play through the swing.");
                }
            }
            foreach (string name in new[] { "Jump_Standing", "Airborne_Standing", "Jump_Running", "Airborne_Running" })
            {
                var state = actions.Select(s => s.state).FirstOrDefault(s => s.name == name);
                check(state != null, "Missing non-sprint jump state " + name);
                if (state == null) continue;
                var clip = state.motion as AnimationClip;
                check(clip != null && clip.isHumanMotion && !clip.isLooping, name + " needs a non-looping humanoid motion.");
                check(state.timeParameterActive && state.timeParameter == "StandingAirTime", name + " must follow jump physics.");
                if (clip == null) continue;
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                check(!settings.loopBlendPositionY && settings.keepOriginalPositionY,
                    name + " must not add authored vertical root travel on top of the physics jump.");
                if (name.EndsWith("_Running"))
                    check(state.motion == actions.First(s => s.state.name == name.Replace("_Running", "_Standing")).state.motion,
                        name + " must use the same motion as the idle jump.");
            }
            if (failures > 0) throw new InvalidOperationException($"Animation audit: {failures} errors. See Console.");
            Debug.Log("Animation audit passed: imported motions, speed bands, attack events and speed parameters. Visual foot contact still requires Play Mode.", controller);
        }

        [MenuItem("Tools/Combat/Validate Running Jump Displacement")]
        public static void ValidateRunningJumpDisplacement()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Run the displacement audit outside Play Mode.");
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerManager>();
            if (player == null) throw new InvalidOperationException("Open a scene containing the player first.");
            var source = player.GetComponentInChildren<Animator>();
            var clone = UnityEngine.Object.Instantiate(source.gameObject);
            clone.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                // Evaluate the real controller/clip on a disposable rig, without gameplay
                // scripts or root-motion application. NEVER recenter hips between samples:
                // that would hide exactly the mesh-versus-capsule drift this test detects.
                foreach (var script in clone.GetComponentsInChildren<MonoBehaviour>())
                    UnityEngine.Object.DestroyImmediate(script);
                var animator = clone.GetComponent<Animator>();
                animator.enabled = true;
                animator.fireEvents = false;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                int layer = animator.GetLayerIndex("Override");
                for (int i = 1; i < animator.layerCount; i++) animator.SetLayerWeight(i, i == layer ? 1f : 0f);
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                foreach (string state in new[] { "Jump_Running", "Airborne_Running" })
                foreach (bool mirror in new[] { false, true })
                {
                    animator.SetBool("isInteracting", true);
                    animator.SetBool("isAirborne", true);
                    animator.SetBool("AirMirror", mirror);
                    Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
                    Action sample = () =>
                    {
                        Vector3 position = animator.transform.InverseTransformPoint(hips.position);
                        min = Vector3.Min(min, position);
                        max = Vector3.Max(max, position);
                    };
                    for (int frame = 0; frame <= 30; frame++)
                    {
                        animator.SetFloat("StandingAirTime", frame / 30f);
                        animator.Play("Override." + state, layer, 0f);
                        animator.Update(0f);
                        sample();
                    }
                    animator.SetBool("isInteracting", false);
                    animator.SetBool("isAirborne", false);
                    animator.CrossFadeInFixedTime("Override.Empty", 0.16f, layer);
                    for (int frame = 0; frame < 12; frame++) { animator.Update(0.02f); sample(); }
                    Vector3 span = max - min;
                    float excursion = new Vector2(span.x, span.z).magnitude;
                    if (excursion > 0.35f)
                        throw new InvalidOperationException($"{state}, mirror={mirror}: mesh moves {excursion:F3}m relative to its root during jump/landing.");
                    Debug.Log($"Jump displacement audit passed: {state}, mirror={mirror}, planar excursion={excursion:F3}m.");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(clone); }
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