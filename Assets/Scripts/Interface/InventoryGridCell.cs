using UnityEngine;
using UnityEngine.EventSystems;

namespace BON
{
    public class InventoryGridCell : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public InventoryMenuUI menu;
        public int index;
        public void OnPointerEnter(PointerEventData eventData) { menu.SelectItem(index, false); }
        public void OnPointerExit(PointerEventData eventData) { menu.ClearHighlight(index); }
        public void OnSelect(BaseEventData eventData) { menu.SelectItem(index, true); }
        public void OnDeselect(BaseEventData eventData) { menu.ClearHighlight(index); }
    }
}