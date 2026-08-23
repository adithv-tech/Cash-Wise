using System.Collections.Generic;
using Islebound.Core.Data;
using Islebound.Core.Maths;
using Islebound.Core.Survival;

namespace Islebound.Core.Interaction
{
    /// <summary>One possible drop from a harvestable node.</summary>
    public struct ResourceYield
    {
        public string ItemId;
        public int MinQuantity;
        public int MaxQuantity;

        /// <summary>0-1 chance this entry drops at all. 1 for the node's staple material.</summary>
        public float Chance;

        public ResourceYield(string itemId, int minQuantity, int maxQuantity, float chance)
        {
            ItemId = itemId;
            MinQuantity = minQuantity;
            MaxQuantity = maxQuantity;
            Chance = chance;
        }

        public static ResourceYield Always(string itemId, int min, int max)
        {
            return new ResourceYield(itemId, min, max, 1f);
        }
    }

    /// <summary>
    /// A harvestable world node — a tree, an ore vein, a berry bush, an ancient artifact pedestal.
    ///
    /// Harvesting is per-hit rather than instant: each interaction spends stamina, drops partial
    /// yields, and advances the node toward depletion, which is what makes tool tier and stamina
    /// management matter. Depleted nodes respawn on a timer driven by <see cref="Tick"/>.
    /// </summary>
    public sealed class ResourceNode : IInteractable
    {
        private readonly List<ResourceYield> yields = new List<ResourceYield>();
        private float respawnTimer;

        public ResourceNode(string interactableId, string displayName, int totalHits)
        {
            InteractableId = interactableId;
            DisplayName = displayName;
            MaxHits = totalHits < 1 ? 1 : totalHits;
            HitsRemaining = MaxHits;
            InteractionRange = 2.5f;
            StaminaPerHit = 8f;
            RespawnSeconds = 300f;
            HarvestVerb = "Harvest";
        }

        public string InteractableId { get; private set; }

        public InteractionKind Kind { get { return InteractionKind.ResourceNode; } }

        public string DisplayName { get; set; }

        public Vec3 Position { get; set; }

        public float InteractionRange { get; set; }

        /// <summary>Minimum tool tier required; 0 means bare hands will do.</summary>
        public int RequiredToolTier { get; set; }

        public float StaminaPerHit { get; set; }

        public int MaxHits { get; private set; }

        public int HitsRemaining { get; private set; }

        public bool IsDepleted { get { return HitsRemaining <= 0; } }

        /// <summary>Seconds to regrow. Zero or less means the node never returns.</summary>
        public float RespawnSeconds { get; set; }

        public float RespawnTimer { get { return respawnTimer; } }

        /// <summary>"Chop", "Mine", "Gather" — drives the prompt verb.</summary>
        public string HarvestVerb { get; set; }

        public IReadOnlyList<ResourceYield> Yields { get { return yields; } }

        public ResourceNode WithYield(ResourceYield resourceYield)
        {
            yields.Add(resourceYield);
            return this;
        }

        /// <summary>Advances the respawn timer. Called by the island streaming tick.</summary>
        public void Tick(float deltaSeconds)
        {
            if (!IsDepleted || RespawnSeconds <= 0f)
            {
                return;
            }

            respawnTimer -= deltaSeconds;
            if (respawnTimer <= 0f)
            {
                HitsRemaining = MaxHits;
                respawnTimer = 0f;
            }
        }

        public bool IsAvailable(InteractionContext context)
        {
            return !IsDepleted;
        }

        public InteractionPrompt GetPrompt(InteractionContext context)
        {
            if (IsDepleted)
            {
                return InteractionPrompt.Disabled(HarvestVerb, DisplayName, "Depleted");
            }

            if (context.EquippedToolTier < RequiredToolTier)
            {
                return InteractionPrompt.Disabled(
                    HarvestVerb, DisplayName, "Needs a tier " + RequiredToolTier + " tool");
            }

            if (context.Vitals != null && context.Vitals.Stamina < StaminaPerHit)
            {
                return InteractionPrompt.Disabled(HarvestVerb, DisplayName, "Too exhausted");
            }

            return InteractionPrompt.Enabled(HarvestVerb, DisplayName);
        }

        public InteractionResult Interact(InteractionContext context)
        {
            if (IsDepleted)
            {
                return InteractionResult.Failed(InteractionFailure.Depleted, DisplayName + " is depleted.");
            }

            if (context.EquippedToolTier < RequiredToolTier)
            {
                return InteractionResult.Failed(
                    InteractionFailure.MissingTool,
                    "A tier " + RequiredToolTier + " tool is needed here.");
            }

            // Stamina is spent through Vitals so buffs and the exhaustion latch apply, and it is
            // charged before any yield is rolled — a swing that cannot be paid for does not land.
            if (context.Vitals != null && !context.Vitals.TrySpendStamina(StaminaPerHit))
            {
                return InteractionResult.Failed(
                    InteractionFailure.InsufficientStamina, "Not enough stamina.");
            }

            HitsRemaining--;
            if (IsDepleted)
            {
                respawnTimer = RespawnSeconds;
            }

            return GrantYields(context);
        }

        /// <summary>Restores saved harvest progress.</summary>
        public void Restore(int hitsRemaining, float respawnTimerSeconds)
        {
            HitsRemaining = MathUtil.ClampInt(hitsRemaining, 0, MaxHits);
            respawnTimer = MathUtil.Max(0f, respawnTimerSeconds);
        }

        private InteractionResult GrantYields(InteractionContext context)
        {
            List<ItemStack> granted = new List<ItemStack>();
            List<ItemStack> overflowed = new List<ItemStack>();

            DeterministicRandom random = context.World != null
                ? context.World.Random
                : new DeterministicRandom(1u);

            for (int i = 0; i < yields.Count; i++)
            {
                ResourceYield entry = yields[i];
                if (entry.Chance < 1f && !random.Chance(entry.Chance))
                {
                    continue;
                }

                int quantity = random.Range(entry.MinQuantity, entry.MaxQuantity + 1);
                if (quantity <= 0)
                {
                    continue;
                }

                int leftover = context.Player.Inventory.Add(entry.ItemId, quantity);
                int stored = quantity - leftover;

                if (stored > 0)
                {
                    granted.Add(new ItemStack(entry.ItemId, stored));
                }

                // Anything that did not fit is handed back so the caller can drop it in the world
                // rather than deleting it.
                if (leftover > 0)
                {
                    overflowed.Add(new ItemStack(entry.ItemId, leftover));
                }
            }

            InteractionResult result = InteractionResult.Ok(
                IsDepleted ? DisplayName + " is spent." : null);
            result.ItemsGranted = granted;
            result.ItemsOverflowed = overflowed;
            result.Progress = MaxHits <= 0 ? 1f : 1f - ((float)HitsRemaining / MaxHits);
            result.InProgress = !IsDepleted;

            if (granted.Count == 0 && overflowed.Count > 0)
            {
                result.Failure = InteractionFailure.InventoryFull;
                result.Message = "Your pack is full.";
            }

            return result;
        }
    }
}
