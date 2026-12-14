using System;
using System.Collections.Generic;

namespace BON
{
    [Serializable]
    public class InventoryStack
    {
        public Item item;
        public int quantity = 1;
        public InventoryStack(Item item, int quantity = 1) { this.item = item; this.quantity = quantity; }
    }

    // Shared by pickups, rewards and the menu. Unique items always occupy their own cell.
    public static class InventoryStacks
    {
        public static void Add(List<InventoryStack> stacks, Item item, int quantity)
        {
            if (item == null || quantity <= 0) return;
            int limit = item.MaxStack;
            if (limit > 1)
                foreach (var stack in stacks)
                {
                    if (stack == null || stack.item != item || stack.quantity >= limit) continue;
                    int added = Math.Min(quantity, limit - Math.Max(0, stack.quantity));
                    stack.quantity = Math.Max(0, stack.quantity) + added;
                    quantity -= added;
                    if (quantity == 0) return;
                }
            while (quantity > 0)
            {
                int added = Math.Min(quantity, limit);
                stacks.Add(new InventoryStack(item, added));
                quantity -= added;
            }
        }

        public static List<InventoryStack> Sorted(IEnumerable<InventoryStack> stacks, InventoryCategory category)
        {
            var result = new List<InventoryStack>();
            foreach (var stack in stacks)
                if (stack != null && stack.item != null && stack.quantity > 0 && stack.item.inventoryCategory == category)
                    result.Add(stack);
            // Stable alphabetical order, including equal names and split stacks.
            return System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderBy(result,
                stack => stack.item.itemName ?? "", StringComparer.OrdinalIgnoreCase));
        }
    }
}