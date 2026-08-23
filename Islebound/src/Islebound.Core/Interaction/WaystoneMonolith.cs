using System;
using Islebound.Core.Maths;
using Islebound.Core.Progression;

namespace Islebound.Core.Interaction
{
    /// <summary>
    /// A ruin monolith. Once the Waystone Core is recovered, interacting with one attunes it and
    /// adds it to the fast-travel network. Before that it is scenery with a hint attached, which
    /// is deliberate: the player should walk past several of these and understand what they have
    /// found the moment the relic is claimed.
    /// </summary>
    public sealed class WaystoneMonolith : IInteractable
    {
        public WaystoneMonolith(string interactableId, string displayName)
        {
            InteractableId = interactableId;
            DisplayName = displayName;
            InteractionRange = 3.5f;
        }

        /// <summary>Raised when a monolith is attuned, so the map screen can add the pin.</summary>
        public event Action<WaystoneMonolith> Attuned;

        public string InteractableId { get; private set; }

        public InteractionKind Kind { get { return InteractionKind.Waystone; } }

        public string DisplayName { get; set; }

        public Vec3 Position { get; set; }

        public float InteractionRange { get; set; }

        /// <summary>Where the player materialises; offset from the monolith so they do not clip it.</summary>
        public Vec3 ArrivalPoint { get; set; }

        public bool IsAttuned { get; private set; }

        public bool IsAvailable(InteractionContext context)
        {
            return true;
        }

        public InteractionPrompt GetPrompt(InteractionContext context)
        {
            if (context.Player == null || !context.Player.HasRelic(RelicIds.WaystoneCore))
            {
                return InteractionPrompt.Disabled("Touch", DisplayName, "The stone is dormant");
            }

            return IsAttuned
                ? InteractionPrompt.Enabled("Travel from", DisplayName)
                : InteractionPrompt.Enabled("Attune", DisplayName);
        }

        public InteractionResult Interact(InteractionContext context)
        {
            if (context.Player == null || !context.Player.HasRelic(RelicIds.WaystoneCore))
            {
                return InteractionResult.Failed(
                    InteractionFailure.MissingItem,
                    "The carvings are cold. Something is missing from their centre.");
            }

            if (IsAttuned)
            {
                return InteractionResult.Ok("The network opens before you.");
            }

            IsAttuned = true;
            if (Attuned != null)
            {
                Attuned(this);
            }

            return InteractionResult.Ok(DisplayName + " hums into life.");
        }

        /// <summary>Restores the attunement flag after a load.</summary>
        public void Restore(bool isAttuned)
        {
            IsAttuned = isAttuned;
        }
    }
}
