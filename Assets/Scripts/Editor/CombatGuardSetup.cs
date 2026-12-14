using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    public static class CombatGuardSetup
    {
        [MenuItem("Tools/Combat/Set Up Multi-Hand Guards")]
        public static void SetUp()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Set up guard assets outside Play Mode.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller");
            var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Data/Animations/Humanoid/Bundles/Straight_Sword_Anim_1.1_Block_Roll_Death_Equip.fbx")
                .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToDictionary(c => c.name);
            var oh = clips["straight_sword_oh_guard_idle_01"];
            for (int side = 0; side < 3; side++)
            {
                string name = side == 0 ? "Guard Right" : side == 1 ? "Guard Left" : "Guard Two-Handed";
                if (controller.layers.Any(l => l.name == name))
                {
                    // Upgrade existing controllers as well as creating new layers.
                    if (side == 2)
                    {
                        var upgraded = controller.layers;
                        upgraded[Array.FindIndex(upgraded, l => l.name == name)].avatarMask = LoadGuardMask(side);
                        controller.layers = upgraded;
                    }
                    continue;
                }
                var mask = LoadGuardMask(side);
                var machine = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(machine, controller);
                var weapon = machine.AddState(side == 2 ? "Hold" : "Weapon");
                if (side != 2) weapon.motion = oh;
                weapon.mirror = side == 1;
                machine.defaultState = weapon;
                if (side < 2)
                {
                    var shield = machine.AddState("Shield");
                    shield.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(ShieldGuardPoseSetup.RaisedClipPath(side == 1))
                        ?? AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Data/Animations/Humanoid/Attacks/Shield/Block_Shield_" + (side == 0 ? "Right" : "Left") + ".anim");
                }
                var layers = controller.layers.ToList();
                layers.Insert(layers.FindIndex(l => l.name == "Equipment Right"), new AnimatorControllerLayer
                {
                    name = name, stateMachine = machine, avatarMask = mask,
                    defaultWeight = 0f, syncedLayerIndex = -1, blendingMode = AnimatorLayerBlendingMode.Override
                });
                controller.layers = layers.ToArray();
            }
            EditorUtility.SetDirty(controller);
            GuardPresentationSetup.Configure();
        }

        // Exclude the spine too: the head inherits torso motion even when masked out.
        private const string MaskFolder = "Assets/Data/Animations/Controllers and Masks/Masks/";
        private const string TwoHandedGuardMaskPath = MaskFolder + "Guard Two-Handed.mask";

        private static AvatarMask LoadGuardMask(int side)
        {
            if (side < 2)
                return AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskFolder + (side == 0 ? "Equipment Right" : "Equipment Left") + ".mask");
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(TwoHandedGuardMaskPath);
            bool create = mask == null;
            if (create) mask = new AvatarMask { name = "Guard Two-Handed" };
            var parts = new[] { AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
                AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers, AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK };
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, parts.Contains(part));
            if (create) AssetDatabase.CreateAsset(mask, TwoHandedGuardMaskPath);
            else EditorUtility.SetDirty(mask);
            return mask;
        }
    }
}