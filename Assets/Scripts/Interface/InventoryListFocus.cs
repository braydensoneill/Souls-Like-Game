using UnityEngine;
using UnityEngine.EventSystems;

namespace BON
{
    // Neutral navigation target: opening with a mouse needn't highlight an arbitrary item.
    public class InventoryListFocus : MonoBehaviour, IMoveHandler, ISubmitHandler
    {
        public InventoryMenuUI menu;
        public void OnMove(AxisEventData data)
        {
            if (data.moveDir == MoveDirection.Down || data.moveDir == MoveDirection.Up) menu.FocusFirstItem();
        }
        public void OnSubmit(BaseEventData data) { menu.FocusFirstItem(); }
    }
}