using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BON.Editor
{
    public static class ChargeAnimationSetup
    {
        private const string ControllerPath = "Assets/Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller";
        private const string PreviewPath = "Assets/Data/Animations/Humanoid/Attacks/Melee/Light Attack Charge Preview.anim";
        private const string MaskPath = "Assets/Data/Animations/Controllers and Masks/Masks/Charge Upper Body.mask";

        [MenuItem("Tools/Combat/Set Up Heavy Charge Preview")]
        public static void SetUp()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Set up charge assets outside Play Mode.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                "Assets/Data/Animations/Humanoid/Attacks/Melee/" + ChargeAnimationRules.PreviewSourceAttackName + ".anim");
            var preview = AssetDatabase.LoadAssetAtPath<AnimationClip>(PreviewPath);
            bool create = preview == null;
            if (create) preview = new AnimationClip();
            else Undo.RecordObject(preview, "Rebuild light attack charge preview");
            EditorUtility.CopySerialized(source, preview);
            preview.name = ChargeAnimationRules.PreviewClipName;
            preview.hideFlags = HideFlags.None;
            // Always refresh existing previews too; otherwise changing the source
            // in this setup tool silently leaves the previous heavy pose installed.
            AnimationUtility.SetAnimationEvents(preview, new AnimationEvent[0]);
            var settings = AnimationUtility.GetAnimationClipSettings(preview);
            settings.loopTime = false;
            settings.loopBlendPositionXZ = settings.loopBlendPositionY = false;
            settings.keepOriginalPositionY = true;
            AnimationUtility.SetAnimationClipSettings(preview, settings);
            if (create) AssetDatabase.CreateAsset(preview, PreviewPath);
            else EditorUtility.SetDirty(preview);
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
            if (mask == null)
            {
                mask = new AvatarMask { name = "Charge Upper Body" };
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                    mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
                foreach (var part in new[] { AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head,
                    AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
                    AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers,
                    AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK })
                    mask.SetHumanoidBodyPartActive(part, true);
                AssetDatabase.CreateAsset(mask, MaskPath);
            }
            if (!controller.parameters.Any(p => p.name == "ChargePoseTime"))
                controller.AddParameter("ChargePoseTime", AnimatorControllerParameterType.Float);
            if (!controller.layers.Any(layer => layer.name == "Heavy Charge"))
            {
                var machine = new AnimatorStateMachine { name = "Heavy Charge", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(machine, controller);
                var state = machine.AddState("Anticipation");
                state.motion = preview;
                state.speed = 0f;
                state.timeParameter = "ChargePoseTime";
                state.timeParameterActive = true;
                machine.defaultState = state;
                var layers = controller.layers.ToList();
                layers.Insert(layers.FindIndex(layer => layer.name == "Override"), new AnimatorControllerLayer
                {
                    name = "Heavy Charge", avatarMask = mask, defaultWeight = 0f,
                    stateMachine = machine, blendingMode = AnimatorLayerBlendingMode.Override,
                    syncedLayerIndex = -1
                });
                controller.layers = layers.ToArray();
            }
            var chargeLayer = controller.layers.First(layer => layer.name == "Heavy Charge");
            foreach (var child in chargeLayer.stateMachine.states)
            {
                child.state.motion = preview;
                EditorUtility.SetDirty(child.state);
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }
    }
}