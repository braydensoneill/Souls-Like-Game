using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BON.Editor
{
    /// <summary>Runs against production inventory code, without requiring test assemblies or a scene.</summary>
    public static class InventoryValidation
    {
        [MenuItem("Tools/Tests/Validate Inventory Rules")]
        public static void Run()
        {
            var assets = new List<UnityEngine.Object>();
            GameObject player = null;
            GameObject viewport = null;
            int assertions = 0;
            Action<bool, string> check = (condition, message) =>
            {
                assertions++;
                if (!condition) throw new Exception("Inventory validation: " + message);
            };
            try
            {
                Item item = ScriptableObject.CreateInstance<Item>(); assets.Add(item); item.itemName = "Apple";
                check(item.Description == "Placeholder", "empty description fallback");
                item.description = "  \n "; check(item.Description == "Placeholder", "whitespace description fallback");
                item.description = "Restores health."; check(item.Description == item.description, "authored description");
                foreach (InventoryCategory category in Enum.GetValues(typeof(InventoryCategory)))
                {
                    item.inventoryCategory = category;
                    item.isAmmunition = false;
                    var stacks = new List<InventoryStack>();
                    InventoryStacks.Add(stacks, item, 41);
                    bool stackable = category == InventoryCategory.Consumables || category == InventoryCategory.Materials;
                    check(stacks.Count == (stackable ? 3 : 41), category + " slot count");
                    check(stacks[0].quantity == (stackable ? 20 : 1), category + " stack limit");
                    if (stackable) check(stacks[2].quantity == 1, category + " remainder");
                }
                item.inventoryCategory = InventoryCategory.Range; item.isAmmunition = true;
                var ammo = new List<InventoryStack>();
                InventoryStacks.Add(ammo, item, 1000000); InventoryStacks.Add(ammo, item, 2000000);
                check(ammo.Count == 1 && ammo[0].quantity == 3000000, "unlimited ammunition stacking");
                item.inventoryCategory = InventoryCategory.Melee;
                check(item.MaxStack == 1, "ammo flag only applies to Range");
                item.inventoryCategory = InventoryCategory.Materials; item.isAmmunition = false;
                var partial = new List<InventoryStack>();
                InventoryStacks.Add(partial, item, 17); InventoryStacks.Add(partial, item, 7);
                check(partial.Count == 2 && partial[0].quantity == 20 && partial[1].quantity == 4, "fill partial stack first");
                InventoryStacks.Add(partial, null, 2); InventoryStacks.Add(partial, item, 0); InventoryStacks.Add(partial, item, -1);
                check(partial.Count == 2, "invalid additions ignored");
                Item other = ScriptableObject.CreateInstance<Item>(); assets.Add(other);
                other.itemName = "banana"; other.inventoryCategory = InventoryCategory.Materials;
                var sort = InventoryStacks.Sorted(new[] { new InventoryStack(other), null, partial[0], partial[1] }, InventoryCategory.Materials);
                check(sort.Count == 3 && sort[0] == partial[0] && sort[1] == partial[1] && sort[2].item == other, "stable case-insensitive alphabetical sort");
                check(InventoryStacks.Sorted(sort, InventoryCategory.Armour).Count == 0, "category isolation");
                Spell spell = ScriptableObject.CreateInstance<Spell>(); assets.Add(spell);
                check(spell.inventoryCategory == InventoryCategory.Magic, "spell category");
                spell.spellDescription = "Legacy spell description";
                check(spell.Description == spell.spellDescription, "legacy spell description preserved");
                spell.description = "New description"; check(spell.Description == spell.description, "base description takes priority");
                WeaponItem weapon = ScriptableObject.CreateInstance<WeaponItem>(); assets.Add(weapon); weapon.weight = 4;
                player = new GameObject("Inventory test player"); player.SetActive(false);
                var inventory = player.AddComponent<PlayerInventory>();
                item.weight = 0.5f;
                inventory.AddItem(weapon, 2); inventory.AddItem(item, 21);
                inventory.rightWeapon = weapon;
                check(inventory.GetItems(InventoryCategory.Melee).Count == 2, "duplicate weapons are separate cells");
                check(inventory.GetItems(InventoryCategory.Materials).Count == 2, "general item stack splitting");
                check(Mathf.Approximately(inventory.CarriedWeight, 18.5f), "equipped owned item not double-counted");
                inventory.weaponsInventory.Clear();
                check(Mathf.Approximately(inventory.CarriedWeight, 14.5f), "legacy equipped-only gear counted once");
                inventory.currentSpell = spell;
                check(inventory.GetItems(InventoryCategory.Magic).Count == 1, "legacy equipped spell visible");
                viewport = new GameObject("Scroll test", typeof(RectTransform)); viewport.SetActive(false);
                var scroll = viewport.AddComponent<InventoryRowScroll>();
                scroll.content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
                scroll.content.SetParent(viewport.transform);
                scroll.itemCount = 48;
                scroll.Reveal(7); check(scroll.FirstRow == 1, "crossing bottom advances one row");
                scroll.Reveal(8); check(scroll.FirstRow == 2, "next boundary advances one row");
                scroll.Reveal(1); check(scroll.FirstRow == 1, "crossing top reveals preceding row");
                scroll.SetRow(100); check(scroll.FirstRow == 41, "bottom clamp");
                scroll.SetRow(-1); check(scroll.FirstRow == 0, "top clamp");
                scroll.itemCount = 2; scroll.SetRow(10); check(scroll.FirstRow == 0, "short category does not scroll");
                Debug.Log("Inventory validation PASS: " + assertions + " assertions.");
            }
            finally
            {
                if (viewport != null) UnityEngine.Object.DestroyImmediate(viewport);
                if (player != null) UnityEngine.Object.DestroyImmediate(player);
                foreach (var asset in assets) UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}