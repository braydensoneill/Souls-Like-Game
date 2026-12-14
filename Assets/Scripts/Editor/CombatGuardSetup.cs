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
            var th = clips["straight_sword_th_guard_idle_01"];
            for (int side = 0; side < 3; side++)
            {
                string name = side == 0 ? "Guard Right" : side == 1 ? "Guard Left" : "Guard Two-Handed";
                if (controller.layers.Any(l => l.name == name)) continue;
                string maskName = side == 0 ? "Equipment Right" : side == 1 ? "Equipment Left" : "Presentation Arms";
                var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/Data/Animations/Controllers and Masks/Masks/" + maskName + ".mask");
                var machine = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(machine, controller);
                var weapon = machine.AddState(side == 2 ? "Hold" : "Weapon");
                weapon.motion = side == 2 ? th : oh;
                weapon.mirror = side == 1;
                machine.defaultState = weapon;
                if (side < 2)
                {
                    var shield = machine.AddState("Shield");
                    shield.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Data/Animations/Humanoid/Attacks/Shield/Block_Shield_" + (side == 0 ? "Right" : "Left") + ".anim");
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
            AssetDatabase.SaveAssets();
        }
    }
}