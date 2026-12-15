using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    public static class GuardPresentationSetup
    {
        [MenuItem("Tools/Animations/Set Up Supported One-Hand Guard")]
        public static void Configure()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller");
            var machine = controller.layers.First(layer => layer.name == "Guard Two-Handed").stateMachine;
            var fullBody = controller.layers.First(layer => layer.name == "Override").stateMachine;
            var shieldHit = AssetDatabase.LoadAllAssetsAtPath("Assets/Data/Animations/Humanoid/Bundles/Straight_Sword_Anim_1.1_Block_Roll_Death_Equip.fbx")
                .OfType<AnimationClip>().First(c => c.name == "straight_sword_oh_guard_block_01");
            var block = AssetDatabase.LoadAssetAtPath<AnimationClip>(CrouchAnimationSetup.BlockPath);
            var reaction = AssetDatabase.LoadAssetAtPath<AnimationClip>(CrouchAnimationSetup.ReactPath);
            if (!block || !reaction || !block.isHumanMotion || !reaction.isHumanMotion)
                throw new System.InvalidOperationException("Convert the two-handed block clips first.");
            var stationary = controller.layers.FirstOrDefault(l => l.name == "Stationary Guard")?.stateMachine;
            if (stationary == null)
            {
                stationary = new AnimatorStateMachine { name = "Stationary Guard", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(stationary, controller);
                var layers = controller.layers.ToList();
                layers.Insert(layers.FindIndex(l => l.name == "Guard Two-Handed") + 1, new AnimatorControllerLayer
                {
                    name = stationary.name, stateMachine = stationary, defaultWeight = 0f, syncedLayerIndex = -1
                });
                controller.layers = layers.ToArray();
            }
            var recovery = controller.layers.FirstOrDefault(l => l.name == "Guard Recovery")?.stateMachine;
            if (recovery == null)
            {
                recovery = new AnimatorStateMachine { name = "Guard Recovery", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(recovery, controller);
                recovery.defaultState = recovery.AddState("Empty");
                var layers = controller.layers.ToList();
                layers.Insert(layers.FindIndex(l => l.name == "Override"), new AnimatorControllerLayer
                {
                    name = recovery.name, stateMachine = recovery, defaultWeight = 1f, syncedLayerIndex = -1,
                    avatarMask = AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/Data/Animations/Controllers and Masks/Masks/Charge Upper Body.mask")
                });
                controller.layers = layers.ToArray();
            }
            foreach (bool left in new[] { false, true })
            {
                string suffix = left ? "_Left" : "";
                string side = left ? "Left" : "Right";
                var shield = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                    "Assets/Data/Animations/Humanoid/Attacks/Shield/Block_Shield_" + side + ".anim");
                SetStationaryPose(stationary, "Hold" + suffix, block, left, new Vector3(300, left ? 120 : 40));
                SetStationaryPose(stationary, "Shield" + side, shield, false, new Vector3(570, left ? 120 : 40));
                var hold = machine.states.FirstOrDefault(s => s.state.name == "Hold" + suffix).state
                    ?? machine.AddState("Hold" + suffix, new Vector3(450, 160));
                hold.motion = block;
                hold.mirror = left;
                hold.writeDefaultValues = machine.defaultState.writeDefaultValues;
                EditorUtility.SetDirty(hold);
                foreach (var layer in new[] { fullBody, recovery })
                {
                    SetReaction(layer, "BlockReact" + suffix, reaction, left, 730);
                    SetReaction(layer, "ShieldReact" + side, shieldHit, !left, 1010);
                }
            }
            EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets();
            Debug.Log("Supported one-hand guard uses the existing two-hand sword block, mirrored for a lone left-hand weapon.");
        }

        private static void SetReaction(AnimatorStateMachine machine, string name, AnimationClip clip, bool mirror, int x)
        {
            var empty = machine.states.First(s => s.state.name == "Empty").state;
            var state = machine.states.FirstOrDefault(s => s.state.name == name).state
                ?? machine.AddState(name, new Vector3(x, mirror ? -160 : -260));
            state.motion = clip;
            state.mirror = mirror;
            state.tag = "BlockReaction";
            var back = state.transitions.FirstOrDefault(t => t.destinationState == empty) ?? state.AddTransition(empty);
            back.hasExitTime = true;
            back.exitTime = 1f - 0.1f / clip.length;
            back.hasFixedDuration = true;
            back.duration = 0.1f;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(back);
        }

        private static void SetStationaryPose(AnimatorStateMachine machine, string name, AnimationClip clip, bool mirror, Vector3 position)
        {
            var state = machine.states.FirstOrDefault(s => s.state.name == name).state ?? machine.AddState(name, position);
            state.motion = clip;
            state.mirror = mirror;
            EditorUtility.SetDirty(state);
        }

        [MenuItem("Tools/Tests/Validate Supported One-Hand Guard")]
        public static void Validate()
        {
            var melee = ScriptableObject.CreateInstance<WeaponItem>(); melee.isMeleeWeapon = true;
            var other = ScriptableObject.CreateInstance<WeaponItem>(); other.isMeleeWeapon = true;
            var empty = ScriptableObject.CreateInstance<WeaponItem>(); empty.isUnarmed = true;
            int count = 0;
            System.Action<bool> check = ok => { count++; if (!ok) throw new System.Exception("Supported guard assertion " + count); };
            try
            {
                check(GuardPoseRules.UseSupportedGrip(BlockingHand.Right, melee, null));
                check(GuardPoseRules.UseSupportedGrip(BlockingHand.Right, melee, empty));
                check(GuardPoseRules.UseSupportedGrip(BlockingHand.Left, empty, melee));
                check(!GuardPoseRules.UseSupportedGrip(BlockingHand.None, melee, empty));
                check(!GuardPoseRules.UseSupportedGrip(BlockingHand.Both, melee, other));
                check(!GuardPoseRules.UseSupportedGrip(BlockingHand.Right, melee, other));
                melee.isShield = true; check(!GuardPoseRules.UseSupportedGrip(BlockingHand.Right, melee, empty)); melee.isShield = false;
                melee.isBow = true; check(!GuardPoseRules.UseSupportedGrip(BlockingHand.Right, melee, empty)); melee.isBow = false;
                melee.isTwoHand = true; check(!GuardPoseRules.UseSupportedGrip(BlockingHand.Right, melee, empty)); melee.isTwoHand = false;
                melee.isFaithCaster = true; check(!GuardPoseRules.UseSupportedGrip(BlockingHand.Right, melee, empty));
                check(!GuardPoseRules.UseSupportedGrip(BlockingHand.Both, empty, empty));
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller");
                var machine = controller.layers.First(layer => layer.name == "Guard Two-Handed").stateMachine;
                var hold = machine.states.First(state => state.state.name == "Hold").state;
                var left = machine.states.First(state => state.state.name == "Hold_Left").state;
                check(left.mirror && left.motion == hold.motion && !hold.mirror);
                Debug.Log("Supported one-hand guard PASS: " + count + " assertions.");
            }
            finally { Object.DestroyImmediate(melee); Object.DestroyImmediate(other); Object.DestroyImmediate(empty); }
        }
    }
}