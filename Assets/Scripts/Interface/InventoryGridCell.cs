using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BON
{
    public class InventoryGridCell : Button
    {
        public InventoryMenuUI menu;
        public int index;
        // Submit (A/Enter) uses Button.onClick. Pointer clicks specify a hand instead.
        public override void OnPointerClick(PointerEventData eventData)
        {
            if (!IsActive() || !IsInteractable()) return;
            if (eventData.button == PointerEventData.InputButton.Left) menu.ActivateItem(index, false);
            else if (eventData.button == PointerEventData.InputButton.Right) menu.ActivateItem(index, true);
        }

        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); menu.SelectItem(index, false); }
        public override void OnPointerExit(PointerEventData e) { base.OnPointerExit(e); menu.ClearHighlight(index); }
        public override void OnSelect(BaseEventData e) { base.OnSelect(e); menu.SelectItem(index, true); }
        public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); menu.ClearHighlight(index); }
    }
}