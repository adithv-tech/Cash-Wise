using System.Collections.Generic;
using Islebound.Core.Data;
using Islebound.Core.Maths;

namespace Islebound.Core.Interaction
{
    /// <summary>
    /// A container: a washed-up crate, a ruin reliquary, or the player's own storage box.
    ///
    /// Ancient chests can be gated behind a relic, which is how the ruins hand out progression in
    /// the order the designers intend rather than in the order the player stumbles across them.
    /// </summary>
    public sealed class LootChest : IInteractable
    {
        private readonly Inventory contents;

        public LootChest(string interactableId, string displayName)
            : this(interactableId, displayName, new Inventory(12, 99))
        {
        }

        public LootChest(string interactableId, string displayName, Inventory contents)
        {
            InteractableId = interactableId;
            DisplayName = displayName;
            this.contents = contents ?? new Inventory(12, 99);
            InteractionRange = 2.2f;
        }

        public string InteractableId { get; private set; }

        public InteractionKind Kind { get { return InteractionKind.Container; } }

        public string DisplayName { get; set; }

        public Vec3 Position { get; set; }

        public float InteractionRange { get; set; }

        public Inventory Contents { get { return contents; } }

        /// <summary>Relic that must be unlocked before the lid will open; null for a mundane chest.</summary>
        public string RequiredRelicId { get; set; }

        /// <summary>True once emptied. One-shot chests stay closed afterwards.</summary>
        public bool HasBeenLooted { get; private set; }

        /// <summary>
        /// True for a story chest that empties in one interaction; false for player storage,
        /// which opens a transfer UI instead.
        /// </summary>
        public bool IsOneShot { get; set; }

        public bool IsAvailable(InteractionContext context)
        {
            return !(IsOneShot && HasBeenLooted);
        }

        public InteractionPrompt GetPrompt(InteractionContext context)
        {
            if (!IsUnlockedFor(context))
            {
                return InteractionPrompt.Disabled("Open", DisplayName, "Sealed by ancient stone");
            }

            if (IsOneShot && HasBeenLooted)
            {
                return InteractionPrompt.Disabled("Open", DisplayName, "Empty");
            }

            return InteractionPrompt.Enabled("Open", DisplayName);
        }

        public InteractionResult Interact(InteractionContext context)
        {
            if (!IsUnlockedFor(context))
            {
                return InteractionResult.Failed(
                    InteractionFailure.MissingItem, "The seal will not yield. Something is missing.");
            }

            if (IsOneShot && HasBeenLooted)
            {
                return InteractionResult.Failed(InteractionFailure.Depleted, DisplayName + " is empty.");
            }

            List<ItemStack> granted = new List<ItemStack>();
            List<ItemStack> overflowed = new List<ItemStack>();

            // Snapshot first: the transfer mutates the chest while iterating otherwise.
            List<ItemStack> snapshot = new List<ItemStack>();
            for (int i = 0; i < contents.Stacks.Count; i++)
            {
                snapshot.Add(contents.Stacks[i].Clone());
            }

            for (int i = 0; i < snapshot.Count; i++)
            {
                ItemStack stack = snapshot[i];
                int leftover = context.Player.Inventory.Add(stack.ItemId, stack.Quantity);
                int moved = stack.Quantity - leftover;

                if (moved > 0)
                {
                    contents.Remove(stack.ItemId, moved);
                    granted.Add(new ItemStack(stack.ItemId, moved));
                }

                // Anything that will not fit stays in the chest, so nothing is ever lost.
                if (leftover > 0)
                {
                    overflowed.Add(new ItemStack(stack.ItemId, leftover));
                }
            }

            if (contents.UsedSlots == 0)
            {
                HasBeenLooted = true;
            }

            if (granted.Count == 0 && overflowed.Count > 0)
            {
                InteractionResult full = InteractionResult.Failed(
                    InteractionFailure.InventoryFull, "Your pack is full.");
                full.ItemsOverflowed = overflowed;
                return full;
            }

            InteractionResult result = InteractionResult.Ok(
                granted.Count == 0 ? DisplayName + " is empty." : null);
            result.ItemsGranted = granted;
            result.ItemsOverflowed = overflowed;
            return result;
        }

        /// <summary>Restores saved contents and looted flag.</summary>
        public void Restore(bool hasBeenLooted)
        {
            HasBeenLooted = hasBeenLooted;
        }

        private bool IsUnlockedFor(InteractionContext context)
        {
            return string.IsNullOrEmpty(RequiredRelicId)
                || (context.Player != null && context.Player.HasRelic(RequiredRelicId));
        }
    }
}
