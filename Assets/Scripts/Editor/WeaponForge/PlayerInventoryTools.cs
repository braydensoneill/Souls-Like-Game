using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BON.Editor
{
    /// <summary>Editor helpers for stocking the scene player's inventory while testing.</summary>
    public static class PlayerInventoryTools
    {
        [MenuItem("Tools/Items/Give Player Random Weapons")]
        private static void GiveFromMenu()
        {
            Debug.Log("[Inventory] Added: " + GiveRandomWeapons(10));
        }

        /// <summary>
        /// Adds <paramref name="count"/> random melee weapons (not already owned) to the scene player's weaponsInventory.
        /// Always includes at least one shield and one two-hander so every hand/sheath layout can be tried.
        /// </summary>
        public static string GiveRandomWeapons(int count, int? seed = null)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Edit the inventory outside Play Mode.");
            PlayerInventory inventory = UnityEngine.Object.FindAnyObjectByType<PlayerInventory>();
            if (inventory == null) throw new InvalidOperationException("Open a scene containing the player.");
            if (inventory.weaponsInventory == null) inventory.weaponsInventory = new List<WeaponItem>();

            List<WeaponItem> pool = AssetDatabase.FindAssets("t:WeaponItem", new[] { WeaponForge.Root })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !path.Contains("/Forged/")) // superseded first-pass output, about to be deleted
                .Select(path => AssetDatabase.LoadAssetAtPath<WeaponItem>(path))
                .Where(item => item != null && !item.isUnarmed && item.modelPrefab != null && !inventory.weaponsInventory.Contains(item))
                .ToList();

            System.Random rng = new System.Random(seed ?? Environment.TickCount);
            List<WeaponItem> picks = new List<WeaponItem>();
            void Take(Func<WeaponItem, bool> filter)
            {
                List<WeaponItem> candidates = pool.Where(filter).ToList();
                if (candidates.Count == 0 || picks.Count >= count) return;
                WeaponItem pick = candidates[rng.Next(candidates.Count)];
                picks.Add(pick);
                pool.Remove(pick);
            }
            Take(item => item.isShield);
            Take(item => item.isTwoHand);
            while (picks.Count < count && pool.Count > 0) Take(item => true);

            bool wasDirty = inventory.gameObject.scene.isDirty;
            Undo.RecordObject(inventory, "Give Random Weapons");
            inventory.weaponsInventory.AddRange(picks);
            PrefabUtility.RecordPrefabInstancePropertyModifications(inventory);
            EditorSceneManager.MarkSceneDirty(inventory.gameObject.scene);
            if (!wasDirty) EditorSceneManager.SaveScene(inventory.gameObject.scene); // never save someone else's pending edits

            return string.Join(", ", picks.Select(item => item.itemName));
        }
    }
}
