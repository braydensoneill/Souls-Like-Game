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
            var hold = machine.states.First(state => state.state.name == "Hold").state;
            var mirrored = machine.states.Select(state => state.state).FirstOrDefault(state => state.name == "Hold_Left");
            if (mirrored == null) mirrored = machine.AddState("Hold_Left", new Vector3(450, 160));
            mirrored.motion = hold.motion;
            mirrored.mirror = true;
            mirrored.writeDefaultValues = hold.writeDefaultValues;
            EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets();
            Debug.Log("Supported one-hand guard uses the existing two-hand sword block, mirrored for a lone left-hand weapon.");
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