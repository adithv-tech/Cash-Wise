using System.Collections.Generic;
using Islebound.Core.Building;
using Islebound.Core.Maths;

namespace Islebound.Core.Interaction
{
    /// <summary>
    /// A snap point on an existing structure (or on levelled terrain, for foundations).
    ///
    /// The socket is the interactable; the piece it will place comes from the player's current
    /// build selection. Routing placement through <see cref="IInteractable"/> means the build
    /// cursor reuses the same focus, prompt, and range rules as every other interaction rather
    /// than running a parallel targeting system.
    /// </summary>
    public sealed class BuildSocket : IInteractable
    {
        private readonly HashSet<StructurePieceType> acceptedTypes = new HashSet<StructurePieceType>();
        private readonly List<string> connectsTo = new List<string>();

        public BuildSocket(string interactableId, BuildingSystem buildingSystem)
        {
            InteractableId = interactableId;
            BuildingSystem = buildingSystem;
            InteractionRange = 4f;
            Rotation = Vec3.Zero;
        }

        public string InteractableId { get; private set; }

        public InteractionKind Kind { get { return InteractionKind.BuildSocket; } }

        public Vec3 Position { get; set; }

        /// <summary>Rotation the placed piece inherits from the socket.</summary>
        public Vec3 Rotation { get; set; }

        public float InteractionRange { get; set; }

        public BuildingSystem BuildingSystem { get; private set; }

        /// <summary>Piece id the player currently has selected in the build menu.</summary>
        public string SelectedPieceId { get; set; }

        /// <summary>True once something has been built here.</summary>
        public bool IsOccupied { get; private set; }

        public IEnumerable<StructurePieceType> AcceptedTypes { get { return acceptedTypes; } }

        /// <summary>Instance ids of the pieces a placement here will be socketed to.</summary>
        public IReadOnlyList<string> ConnectsTo { get { return connectsTo; } }

        public BuildSocket Accepting(StructurePieceType type)
        {
            acceptedTypes.Add(type);
            return this;
        }

        public BuildSocket ConnectedTo(string instanceId)
        {
            if (!string.IsNullOrEmpty(instanceId) && !connectsTo.Contains(instanceId))
            {
                connectsTo.Add(instanceId);
            }

            return this;
        }

        public bool IsAvailable(InteractionContext context)
        {
            return !IsOccupied && !string.IsNullOrEmpty(SelectedPieceId);
        }

        public InteractionPrompt GetPrompt(InteractionContext context)
        {
            StructurePieceDefinition definition = Definition;
            string subject = definition == null ? "structure" : definition.PieceId;

            if (IsOccupied)
            {
                return InteractionPrompt.Disabled("Build", subject, "Occupied");
            }

            if (definition == null)
            {
                return InteractionPrompt.Disabled("Build", "structure", "Nothing selected");
            }

            if (!Accepts(definition.Type))
            {
                return InteractionPrompt.Disabled("Build", subject, "Does not fit here");
            }

            if (!string.IsNullOrEmpty(definition.RequiredBlueprintId)
                && !context.Player.HasBlueprint(definition.RequiredBlueprintId))
            {
                return InteractionPrompt.Disabled("Build", subject, "Blueprint not learned");
            }

            return InteractionPrompt.Enabled("Build", subject);
        }

        public InteractionResult Interact(InteractionContext context)
        {
            if (IsOccupied)
            {
                return InteractionResult.Failed(InteractionFailure.Unavailable, "Something is already here.");
            }

            StructurePieceDefinition definition = Definition;
            if (definition == null)
            {
                return InteractionResult.Failed(InteractionFailure.Unavailable, "Nothing selected to build.");
            }

            if (!Accepts(definition.Type))
            {
                return InteractionResult.Failed(
                    InteractionFailure.Unavailable, "That piece does not fit this socket.");
            }

            PlacementResult placement = BuildingSystem.Place(
                SelectedPieceId, Position, Rotation, connectsTo, context.Player);

            if (!placement.Success)
            {
                return Translate(placement);
            }

            IsOccupied = true;
            return InteractionResult.Ok("Built.");
        }

        /// <summary>Restores the occupied flag after a load.</summary>
        public void Restore(bool isOccupied)
        {
            IsOccupied = isOccupied;
        }

        private StructurePieceDefinition Definition
        {
            get
            {
                return string.IsNullOrEmpty(SelectedPieceId)
                    ? null
                    : BuildingSystem.GetDefinition(SelectedPieceId);
            }
        }

        private bool Accepts(StructurePieceType type)
        {
            return acceptedTypes.Count == 0 || acceptedTypes.Contains(type);
        }

        private static InteractionResult Translate(PlacementResult placement)
        {
            switch (placement.Failure)
            {
                case PlacementFailure.BlueprintLocked:
                    return InteractionResult.Failed(
                        InteractionFailure.Unavailable, "You have not learned that blueprint.");

                case PlacementFailure.MissingMaterials:
                    return InteractionResult.Failed(
                        InteractionFailure.MissingItem, "You lack the materials.");

                case PlacementFailure.Unstable:
                    return InteractionResult.Failed(
                        InteractionFailure.Unavailable,
                        "It will not hold — this span needs a support beneath it.");

                default:
                    return InteractionResult.Failed(InteractionFailure.Unavailable, "It will not go there.");
            }
        }
    }
}
