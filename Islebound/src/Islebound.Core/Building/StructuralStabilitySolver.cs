using System.Collections.Generic;
using Islebound.Core.Maths;

namespace Islebound.Core.Building
{
    /// <summary>
    /// Computes the Structural Stability Index for every placed piece.
    ///
    /// The model is a breadth-first flood from the ground anchors: foundations start at 100, and
    /// each connection hands its neighbour that value minus the neighbour's support cost. A piece
    /// reachable by several routes keeps the best one, which is exactly why dropping a pillar
    /// under a long floor span rescues everything downstream of it. Anything the flood never
    /// reaches has no load path to the ground at all and sits at zero.
    /// </summary>
    public sealed class StructuralStabilitySolver
    {
        public StructuralStabilitySolver()
        {
            MinimumStability = 10f;
            // Pillars carry rather than shed load, so they restore height to the value they pass on.
            PillarSupportBonus = 20f;
        }

        /// <summary>Pieces below this collapse and cannot be placed.</summary>
        public float MinimumStability { get; set; }

        /// <summary>Stability a pillar adds back to what it passes along.</summary>
        public float PillarSupportBonus { get; set; }

        /// <summary>Recomputes <see cref="PlacedStructure.Stability"/> across the whole structure.</summary>
        public void Solve(
            Dictionary<string, PlacedStructure> structures,
            Dictionary<string, StructurePieceDefinition> definitions)
        {
            if (structures == null || structures.Count == 0)
            {
                return;
            }

            Queue<string> frontier = new Queue<string>();

            // Unreached pieces stay at zero, which is what makes a floating structure collapse.
            foreach (PlacedStructure structure in structures.Values)
            {
                structure.Stability = 0f;

                StructurePieceDefinition definition = Lookup(definitions, structure.PieceId);
                if (definition != null && definition.IsGroundAnchor)
                {
                    structure.Stability = 100f;
                    frontier.Enqueue(structure.InstanceId);
                }
            }

            // Relaxation pass: a piece re-enters the queue whenever a better load path is found,
            // so the final value is the strongest route to the ground rather than the first one.
            int guard = 0;
            int maxIterations = structures.Count * structures.Count + 64;

            while (frontier.Count > 0 && guard++ < maxIterations)
            {
                string currentId = frontier.Dequeue();

                PlacedStructure current;
                if (!structures.TryGetValue(currentId, out current))
                {
                    continue;
                }

                IReadOnlyList<string> connections = current.Connections;
                for (int i = 0; i < connections.Count; i++)
                {
                    PlacedStructure neighbour;
                    if (!structures.TryGetValue(connections[i], out neighbour))
                    {
                        continue;
                    }

                    StructurePieceDefinition neighbourDefinition =
                        Lookup(definitions, neighbour.PieceId);

                    if (neighbourDefinition != null && neighbourDefinition.IsGroundAnchor)
                    {
                        continue;
                    }

                    float cost = neighbourDefinition == null ? 20f : neighbourDefinition.SupportCost;
                    float transferred = current.Stability - cost;

                    if (neighbourDefinition != null
                        && neighbourDefinition.Type == StructurePieceType.Pillar)
                    {
                        transferred += PillarSupportBonus;
                    }

                    transferred = MathUtil.Clamp(transferred, 0f, 100f);

                    if (transferred > neighbour.Stability + MathUtil.Epsilon)
                    {
                        neighbour.Stability = transferred;
                        frontier.Enqueue(neighbour.InstanceId);
                    }
                }
            }
        }

        /// <summary>True when the piece has a load path strong enough to stand.</summary>
        public bool IsStable(PlacedStructure structure)
        {
            return structure != null && structure.Stability >= MinimumStability;
        }

        private static StructurePieceDefinition Lookup(
            Dictionary<string, StructurePieceDefinition> definitions, string pieceId)
        {
            StructurePieceDefinition definition;
            return definitions != null && pieceId != null
                && definitions.TryGetValue(pieceId, out definition)
                ? definition
                : null;
        }
    }
}
