using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public enum InventoryCategory { Melee, Range, Magic, Armour, Consumables, Materials }

    [CreateAssetMenu(menuName = "Items/General Item")]
    public class Item : ScriptableObject
    {
        [Header("Item Information")]
        public Sprite itemIcon;
        [Tooltip("Optional inventory display model. Gear defaults to its existing model prefab.")]
        public GameObject previewModel;
        public string itemName;
        [Tooltip("Inventory panel containing this item.")]
        public InventoryCategory inventoryCategory;
        [Tooltip("Only Range ammunition stacks without a limit.")]
        public bool isAmmunition;
        [Min(0)] public float weight = 1f;
        [TextArea(3, 8)] public string description;

        public virtual string Description => string.IsNullOrWhiteSpace(description) ? "Placeholder" : description;
        public int MaxStack => inventoryCategory == InventoryCategory.Range && isAmmunition ? int.MaxValue :
            inventoryCategory == InventoryCategory.Consumables || inventoryCategory == InventoryCategory.Materials ? 20 : 1;
    }
}
