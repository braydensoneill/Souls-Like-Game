using UnityEditor;
using UnityEngine;

namespace BON.Editor
{
    public static class InventoryPresentationAssets
    {
        [MenuItem("Tools/Interface/Set Up Inventory Category Icons")]
        public static void SetUpIcons()
        {
            const string folder = "Assets/Resources/Interface";
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Resources", "Interface");
            var icons = AssetDatabase.LoadAssetAtPath<InventoryCategoryIcons>(folder + "/InventoryCategoryIcons.asset");
            if (icons == null)
            {
                icons = ScriptableObject.CreateInstance<InventoryCategoryIcons>();
                AssetDatabase.CreateAsset(icons, folder + "/InventoryCategoryIcons.asset");
            }
            icons.melee = Load("UI/Sword_Icon.png");
            icons.magic = Load("Weapons/Magic/Staff_Healing.PNG");
            icons.armour = Load("UI/Helmet_Icon.png");
            icons.consumables = Load("Potions/Health Potion Large.PNG");
            icons.materials = Load("UI/Bag_Icon.png");
            // There is no bow artwork in the project yet; Range uses our vector bow symbol.
            EditorUtility.SetDirty(icons);
            AssetDatabase.SaveAssets();
            Debug.Log("Inventory category icons reference existing project artwork.");
        }

        private static Sprite Load(string relativePath)
        {
            string path = "Assets/Data/Interface/Icons/" + relativePath;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new System.InvalidOperationException("Missing category sprite: " + path);
            return sprite;
        }
    }
}