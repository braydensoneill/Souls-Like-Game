using UnityEngine;

namespace BON
{
    [CreateAssetMenu(menuName = "Interface/Inventory Category Icons")]
    public class InventoryCategoryIcons : ScriptableObject
    {
        public Sprite melee, range, magic, armour, consumables, materials;

        public Sprite Get(InventoryCategory category)
        {
            switch (category)
            {
                case InventoryCategory.Melee: return melee;
                case InventoryCategory.Range: return range;
                case InventoryCategory.Magic: return magic;
                case InventoryCategory.Armour: return armour;
                case InventoryCategory.Consumables: return consumables;
                default: return materials;
            }
        }
    }
}