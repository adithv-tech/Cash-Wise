using System;
using System.Collections.Generic;
using Islebound.Core.Data;
using Islebound.Core.Maths;

namespace Islebound.Core.Building
{
    /// <summary>Why a placement was refused, so the build cursor can turn red for the right reason.</summary>
    public enum PlacementFailure
    {
        None = 0,
        UnknownPiece,
        BlueprintLocked,
        MissingMaterials,
        Unstable,
        Occupied
    }

    public struct PlacementResult
    {
        public bool Success;
        public PlacementFailure Failure;
        public PlacedStructure Placed;
        public float ResultingStability;

        public static PlacementResult Ok(PlacedStructure placed)
        {
            PlacementResult result = new PlacementResult();
            result.Success = true;
            result.Placed = placed;
            result.ResultingStability = placed.Stability;
            return result;
        }

        public static PlacementResult Rejected(PlacementFailure failure, float stability)
        {
            PlacementResult result = new PlacementResult();
            result.Failure = failure;
            result.ResultingStability = stability;
            return result;
        }
    }

    /// <summary>
    /// Owns every placed piece and the rules for adding and removing them: blueprint gating,
    /// material cost, and the structural stability check.
    ///
    /// Stability is solved for the whole structure rather than per piece, because a single new
    /// wall can destabilise something three joints away — that only shows up in a graph walk.
    /// </summary>
    public sealed class BuildingSystem
    {
        private readonly Dictionary<string, StructurePieceDefinition> definitions =
            new Dictionary<string, StructurePieceDefinition>(StringComparer.Ordinal);

        private readonly Dictionary<string, PlacedStructure> placed =
            new Dictionary<string, PlacedStructure>(StringComparer.Ordinal);

        private readonly StructuralStabilitySolver solver = new StructuralStabilitySolver();
        private int nextInstanceIndex = 1;

        /// <summary>Raised after a piece is placed and the structure has been re-solved.</summary>
        public event Action<PlacedStructure> StructurePlaced;

        /// <summary>Raised for each piece that collapses, including cascades.</summary>
        public event Action<PlacedStructure> StructureCollapsed;

        public IEnumerable<PlacedStructure> Structures { get { return placed.Values; } }

        public int Count { get { return placed.Count; } }

        public StructuralStabilitySolver Solver { get { return solver; } }

        public void RegisterDefinition(StructurePieceDefinition definition)
        {
            if (definition != null && !string.IsNullOrEmpty(definition.PieceId))
            {
                definitions[definition.PieceId] = definition;
            }
        }

        public StructurePieceDefinition GetDefinition(string pieceId)
        {
            StructurePieceDefinition definition;
            return pieceId != null && definitions.TryGetValue(pieceId, out definition) ? definition : null;
        }

        public PlacedStructure Get(string instanceId)
        {
            PlacedStructure structure;
            return instanceId != null && placed.TryGetValue(instanceId, out structure) ? structure : null;
        }

        /// <summary>
        /// Validates and places a piece. Materials are consumed only once every check has passed,
        /// so a rejected placement never costs the player anything.
        /// </summary>
        public PlacementResult Place(
            string pieceId,
            Vec3 position,
            Vec3 rotation,
            IEnumerable<string> connectTo,
            PlayerState player)
        {
            StructurePieceDefinition definition = GetDefinition(pieceId);
            if (definition == null)
            {
                return PlacementResult.Rejected(PlacementFailure.UnknownPiece, 0f);
            }

            if (!string.IsNullOrEmpty(definition.RequiredBlueprintId)
                && (player == null || !player.HasBlueprint(definition.RequiredBlueprintId)))
            {
                return PlacementResult.Rejected(PlacementFailure.BlueprintLocked, 0f);
            }

            if (player != null && !HasMaterials(definition, player.Inventory))
            {
                return PlacementResult.Rejected(PlacementFailure.MissingMaterials, 0f);
            }

            PlacedStructure structure = new PlacedStructure(NextInstanceId(), pieceId);
            structure.Position = position;
            structure.Rotation = rotation;
            structure.Health = definition.MaxHealth;

            if (connectTo != null)
            {
                foreach (string id in connectTo)
                {
                    PlacedStructure neighbour = Get(id);
                    if (neighbour == null)
                    {
                        continue;
                    }

                    structure.Connect(id);
                    neighbour.Connect(structure.InstanceId);
                }
            }

            placed[structure.InstanceId] = structure;
            solver.Solve(placed, definitions);

            // Speculative placement: if the piece cannot hold itself up, roll the whole thing back.
            if (structure.Stability < solver.MinimumStability)
            {
                float attempted = structure.Stability;
                RemoveInternal(structure, false);
                solver.Solve(placed, definitions);
                return PlacementResult.Rejected(PlacementFailure.Unstable, attempted);
            }

            if (player != null)
            {
                ConsumeMaterials(definition, player.Inventory);
            }

            if (StructurePlaced != null)
            {
                StructurePlaced(structure);
            }

            return PlacementResult.Ok(structure);
        }

        /// <summary>
        /// Removes a piece and collapses anything that depended on it, cascading until the
        /// remaining structure is stable. Returns every piece that came down.
        /// </summary>
        public IReadOnlyList<PlacedStructure> Remove(string instanceId)
        {
            List<PlacedStructure> removed = new List<PlacedStructure>();

            PlacedStructure structure = Get(instanceId);
            if (structure == null)
            {
                return removed;
            }

            RemoveInternal(structure, true);
            removed.Add(structure);

            // Each collapse can orphan more pieces, so re-solve until the structure settles.
            int guard = 0;
            while (guard++ < 512)
            {
                solver.Solve(placed, definitions);

                PlacedStructure doomed = null;
                foreach (PlacedStructure candidate in placed.Values)
                {
                    if (candidate.Stability < solver.MinimumStability)
                    {
                        doomed = candidate;
                        break;
                    }
                }

                if (doomed == null)
                {
                    break;
                }

                RemoveInternal(doomed, true);
                removed.Add(doomed);
            }

            for (int i = 0; i < removed.Count; i++)
            {
                if (StructureCollapsed != null)
                {
                    StructureCollapsed(removed[i]);
                }
            }

            return removed;
        }

        /// <summary>Rehydrates a saved piece without re-running placement validation.</summary>
        public void Restore(PlacedStructure structure)
        {
            if (structure == null || string.IsNullOrEmpty(structure.InstanceId))
            {
                return;
            }

            placed[structure.InstanceId] = structure;

            // Keep the generator ahead of every restored id so new pieces cannot collide.
            int parsed = ParseInstanceIndex(structure.InstanceId);
            if (parsed >= nextInstanceIndex)
            {
                nextInstanceIndex = parsed + 1;
            }
        }

        /// <summary>Re-solves stability after a bulk restore.</summary>
        public void ResolveStability()
        {
            solver.Solve(placed, definitions);
        }

        public void Clear()
        {
            placed.Clear();
            nextInstanceIndex = 1;
        }

        private void RemoveInternal(PlacedStructure structure, bool detachNeighbours)
        {
            placed.Remove(structure.InstanceId);

            if (!detachNeighbours)
            {
                return;
            }

            foreach (PlacedStructure other in placed.Values)
            {
                other.Disconnect(structure.InstanceId);
            }
        }

        private static bool HasMaterials(StructurePieceDefinition definition, Inventory inventory)
        {
            IReadOnlyList<ItemStack> materials = definition.Materials;
            for (int i = 0; i < materials.Count; i++)
            {
                if (!inventory.Has(materials[i].ItemId, materials[i].Quantity))
                {
                    return false;
                }
            }

            return true;
        }

        private static void ConsumeMaterials(StructurePieceDefinition definition, Inventory inventory)
        {
            IReadOnlyList<ItemStack> materials = definition.Materials;
            for (int i = 0; i < materials.Count; i++)
            {
                inventory.Remove(materials[i].ItemId, materials[i].Quantity);
            }
        }

        private string NextInstanceId()
        {
            return "struct_" + nextInstanceIndex++.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static int ParseInstanceIndex(string instanceId)
        {
            int underscore = instanceId.LastIndexOf('_');
            if (underscore < 0 || underscore + 1 >= instanceId.Length)
            {
                return 0;
            }

            int value;
            return int.TryParse(
                instanceId.Substring(underscore + 1),
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out value)
                ? value
                : 0;
        }
    }
}
