using System;
using System.Collections.Generic;

namespace Islebound.Core.Data
{
    /// <summary>A stack of one item type. Maps to an entry of <c>PlayerState.inventory</c>.</summary>
    public sealed class ItemStack
    {
        public string ItemId;
        public int Quantity;
        /// <summary>0-1 condition for tools and weapons; 1 for raw materials.</summary>
        public float Durability;

        public ItemStack() : this(string.Empty, 0, 1f) { }

        public ItemStack(string itemId, int quantity) : this(itemId, quantity, 1f) { }

        public ItemStack(string itemId, int quantity, float durability)
        {
            ItemId = itemId;
            Quantity = quantity;
            Durability = durability;
        }

        public ItemStack Clone() { return new ItemStack(ItemId, Quantity, Durability); }
    }

    /// <summary>
    /// Slot-limited container shared by the player, chests, and NPC trade stock.
    /// Stacking is by item id; partial adds are reported so callers can spill the remainder
    /// onto the ground rather than silently deleting loot.
    /// </summary>
    public sealed class Inventory
    {
        private readonly List<ItemStack> stacks = new List<ItemStack>();

        public Inventory() : this(30, 99) { }

        public Inventory(int slotCount, int maxStackSize)
        {
            SlotCount = slotCount < 1 ? 1 : slotCount;
            MaxStackSize = maxStackSize < 1 ? 1 : maxStackSize;
        }

        public int SlotCount { get; private set; }

        public int MaxStackSize { get; private set; }

        public IReadOnlyList<ItemStack> Stacks { get { return stacks; } }

        public int UsedSlots { get { return stacks.Count; } }

        public bool IsFull { get { return stacks.Count >= SlotCount; } }

        /// <summary>Total count of an item across every stack.</summary>
        public int CountOf(string itemId)
        {
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (string.Equals(stacks[i].ItemId, itemId, StringComparison.Ordinal))
                {
                    total += stacks[i].Quantity;
                }
            }

            return total;
        }

        public bool Has(string itemId, int quantity) { return CountOf(itemId) >= quantity; }

        /// <summary>
        /// Adds up to <paramref name="quantity"/> items, filling partial stacks first.
        /// Returns the number that did not fit (0 when everything was stored).
        /// </summary>
        public int Add(string itemId, int quantity)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                return quantity > 0 ? quantity : 0;
            }

            int remaining = quantity;

            for (int i = 0; i < stacks.Count && remaining > 0; i++)
            {
                if (!string.Equals(stacks[i].ItemId, itemId, StringComparison.Ordinal))
                {
                    continue;
                }

                int space = MaxStackSize - stacks[i].Quantity;
                if (space <= 0)
                {
                    continue;
                }

                int moved = space < remaining ? space : remaining;
                stacks[i].Quantity += moved;
                remaining -= moved;
            }

            while (remaining > 0 && stacks.Count < SlotCount)
            {
                int moved = MaxStackSize < remaining ? MaxStackSize : remaining;
                stacks.Add(new ItemStack(itemId, moved));
                remaining -= moved;
            }

            return remaining;
        }

        /// <summary>Removes items only if the full amount is present. Returns false otherwise.</summary>
        public bool Remove(string itemId, int quantity)
        {
            if (quantity <= 0)
            {
                return true;
            }

            if (!Has(itemId, quantity))
            {
                return false;
            }

            int remaining = quantity;
            for (int i = stacks.Count - 1; i >= 0 && remaining > 0; i--)
            {
                if (!string.Equals(stacks[i].ItemId, itemId, StringComparison.Ordinal))
                {
                    continue;
                }

                int taken = stacks[i].Quantity < remaining ? stacks[i].Quantity : remaining;
                stacks[i].Quantity -= taken;
                remaining -= taken;

                if (stacks[i].Quantity <= 0)
                {
                    stacks.RemoveAt(i);
                }
            }

            return true;
        }

        public void Clear() { stacks.Clear(); }

        /// <summary>Used by the save system when rehydrating a container.</summary>
        public void RestoreStack(ItemStack stack)
        {
            if (stack == null || string.IsNullOrEmpty(stack.ItemId) || stack.Quantity <= 0)
            {
                return;
            }

            stacks.Add(stack);
        }
    }
}
