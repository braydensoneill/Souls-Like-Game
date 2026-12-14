using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BON
{
    // Both wheel input and selection beyond the viewport advance exactly one row.
    public class InventoryRowScroll : ScrollRect
    {
        public float rowHeight = 76;
        public int columns = 1;
        public int visibleRows = 7;
        public int itemCount;
        public int FirstRow { get; private set; }
        public int MaxRow => Mathf.Max(0, Mathf.CeilToInt(itemCount / (float)columns) - visibleRows);

        public void SetRow(int row)
        {
            FirstRow = Mathf.Clamp(row, 0, MaxRow);
            velocity = Vector2.zero;
            content.anchoredPosition = new Vector2(0, FirstRow * rowHeight);
            if (verticalScrollbar != null)
            {
                verticalScrollbar.SetValueWithoutNotify(MaxRow == 0 ? 1 : 1 - FirstRow / (float)MaxRow);
                verticalScrollbar.size = Mathf.Clamp01(visibleRows / Mathf.Max(1f, Mathf.Ceil(itemCount / (float)columns)));
            }
        }

        protected override void SetNormalizedPosition(float value, int axis)
        {
            if (axis == 1 && content != null) SetRow(Mathf.RoundToInt((1 - value) * MaxRow));
            else base.SetNormalizedPosition(value, axis);
        }

        public void Reveal(int index)
        {
            int row = index / columns;
            if (row < FirstRow) SetRow(row);
            else if (row >= FirstRow + visibleRows) SetRow(row - visibleRows + 1);
        }

        public override void OnScroll(PointerEventData data)
        {
            if (Mathf.Abs(data.scrollDelta.y) > 0.01f) SetRow(FirstRow + (data.scrollDelta.y < 0 ? 1 : -1));
        }
        public override void OnBeginDrag(PointerEventData data) { }
        public override void OnDrag(PointerEventData data) { }
        public override void OnEndDrag(PointerEventData data) { }
    }
}