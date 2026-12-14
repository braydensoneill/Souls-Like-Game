using UnityEditor;
using UnityEngine;

namespace BON.Editor
{
    public static class InventoryItemMigration
    {
        [MenuItem("Tools/Items/Tag Existing Inventory Items")]
        public static void TagExistingItems()
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Item", new[] { "Assets/Data/Items" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Item item = AssetDatabase.LoadAssetAtPath<Item>(path);
                if (item == null) continue;
                InventoryCategory category = item.inventoryCategory;
                if (item is Spell || path.Contains("/Magic/") || path.Contains("/Spells/")) category = InventoryCategory.Magic;
                else if (path.Contains("/Ranged/") || path.Contains("/Range/")) category = InventoryCategory.Range;
                else if (path.Contains("/Melee/")) category = InventoryCategory.Melee;
                else if (path.Contains("/Armour/")) category = InventoryCategory.Armour;
                else if (path.Contains("/Potions/") || path.Contains("/Consumables/")) category = InventoryCategory.Consumables;
                else if (path.Contains("/Materials/")) category = InventoryCategory.Materials;
                Undo.RecordObject(item, "Tag inventory item");
                item.inventoryCategory = category;
                // Persist all newly added fields, including weight and the empty description.
                EditorUtility.SetDirty(item);
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Tagged " + count + " inventory item assets.");
        }
    }
}