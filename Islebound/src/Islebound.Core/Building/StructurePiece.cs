using System;
using System.Collections.Generic;
using Islebound.Core.Data;
using Islebound.Core.Maths;

namespace Islebound.Core.Building
{
    /// <summary>Piece families in the modular construction kit.</summary>
    public enum StructurePieceType
    {
        Foundation = 0,
        Pillar,
        Wall,
        Floor,
        Roof,
        Window,
        Door,
        Decoration,
        Farmplot
    }

    /// <summary>Authored definition of a buildable piece.</summary>
    public sealed class StructurePieceDefinition
    {
        private readonly List<ItemStack> materials = new List<ItemStack>();

        public StructurePieceDefinition(string pieceId, StructurePieceType type)
        {
            PieceId = pieceId;
            Type = type;
            SupportCost = DefaultSupportCost(type);
            IsGroundAnchor = type == StructurePieceType.Foundation;
            MaxHealth = 100f;
        }

        public string PieceId { get; private set; }

        public StructurePieceType Type { get; private set; }

        /// <summary>Blueprint that must be unlocked before this can be placed; null when starter-tier.</summary>
        public string RequiredBlueprintId { get; set; }

        /// <summary>Materials consumed on placement.</summary>
        public IReadOnlyList<ItemStack> Materials { get { return materials; } }

        /// <summary>
        /// Stability points this piece costs the structure it hangs off. Heavy pieces (roofs,
        /// floors) cost more, which is what forces pillars under long spans.
        /// </summary>
        public float SupportCost { get; set; }

        /// <summary>True for pieces that sit on terrain and are therefore fully stable by themselves.</summary>
        public bool IsGroundAnchor { get; set; }

        public float MaxHealth { get; set; }

        public StructurePieceDefinition WithMaterial(string itemId, int quantity)
        {
            materials.Add(new ItemStack(itemId, quantity));
            return this;
        }

        private static float DefaultSupportCost(StructurePieceType type)
        {
            switch (type)
            {
                case StructurePieceType.Foundation: return 0f;
                // Pillars carry load rather than shed it, so they cost almost nothing to hang.
                case StructurePieceType.Pillar: return 5f;
                case StructurePieceType.Wall: return 15f;
                case StructurePieceType.Floor: return 25f;
                case StructurePieceType.Roof: return 20f;
                case StructurePieceType.Window: return 15f;
                case StructurePieceType.Door: return 15f;
                case StructurePieceType.Farmplot: return 10f;
                default: return 8f;
            }
        }
    }

    /// <summary>
    /// A piece placed in the world. Position and rotation are stored here rather than read back
    /// from the engine transform, so the save file is the authority and a reloaded base is
    /// byte-identical to the one the player left.
    /// </summary>
    public sealed class PlacedStructure
    {
        private readonly List<string> connections = new List<string>();

        public PlacedStructure(string instanceId, string pieceId)
        {
            InstanceId = instanceId;
            PieceId = pieceId;
            Health = 100f;
            Stability = 100f;
            Scale = Vec3.One;
        }

        public string InstanceId { get; private set; }

        public string PieceId { get; private set; }

        public Vec3 Position { get; set; }

        /// <summary>Euler angles in degrees.</summary>
        public Vec3 Rotation { get; set; }

        public Vec3 Scale { get; set; }

        public float Health { get; set; }

        /// <summary>0-100, recomputed by the stability solver after every placement or removal.</summary>
        public float Stability { get; set; }

        /// <summary>Instance ids of the pieces this one is socketed to.</summary>
        public IReadOnlyList<string> Connections { get { return connections; } }

        public void Connect(string otherInstanceId)
        {
            if (!string.IsNullOrEmpty(otherInstanceId)
                && !connections.Contains(otherInstanceId)
                && !string.Equals(otherInstanceId, InstanceId, StringComparison.Ordinal))
            {
                connections.Add(otherInstanceId);
            }
        }

        public void Disconnect(string otherInstanceId)
        {
            connections.Remove(otherInstanceId);
        }
    }
}
