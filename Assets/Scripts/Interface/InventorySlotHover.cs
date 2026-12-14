using UnityEngine;
using UnityEngine.EventSystems;

namespace BON
{
    public sealed class InventorySlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal InventoryMenuUI menu;
        private Item item;
        private bool hovered;

        internal void Bind(WeaponItem equipped)
        {
            item = equipped != null && !equipped.isUnarmed ? equipped : null;
            if (hovered) menu.ShowSlotDetails(item);
        }

        public void OnPointerEnter(PointerEventData data)
        {
            hovered = true;
            menu.ShowSlotDetails(item);
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (!hovered) return;
            hovered = false;
            menu.ShowSlotDetails(null);
        }

        private void OnDisable() => hovered = false;
    }
}