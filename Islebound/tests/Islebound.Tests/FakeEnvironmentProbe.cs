using Islebound.Core.Locomotion;
using Islebound.Core.Maths;
using Islebound.Core.World;

namespace Islebound.Tests
{
    /// <summary>
    /// A scriptable stand-in for the engine's physics queries. Every value is a settable field,
    /// so a test can put the pawn on a cliff, in the surf, or at a helm in one line.
    /// </summary>
    public sealed class FakeEnvironmentProbe : IEnvironmentProbe
    {
        public FakeEnvironmentProbe()
        {
            GroundedValue = true;
            GroundNormalValue = Vec3.Up;
            BiomeValue = Biome.CoastalBeach;
            HeightAboveGroundValue = 0f;
            ClimbSurfaceValue = new ClimbSurface();
        }

        public Vec3 PositionValue;
        public bool GroundedValue;
        public Vec3 GroundNormalValue;
        public Biome BiomeValue;
        public bool HasLightValue;
        public float SubmersionDepthValue;
        public bool WadingValue;
        public float HeightAboveGroundValue;
        public bool HasClimbSurface;
        public ClimbSurface ClimbSurfaceValue;
        public Boat BoatValue;

        public Vec3 Position { get { return PositionValue; } }

        public bool IsGrounded { get { return GroundedValue; } }

        public Vec3 GroundNormal { get { return GroundNormalValue; } }

        public float HeightAboveGround { get { return HeightAboveGroundValue; } }

        public Biome CurrentBiome { get { return BiomeValue; } }

        public bool HasLightSource { get { return HasLightValue; } }

        public float SubmersionDepth { get { return SubmersionDepthValue; } }

        public bool IsInWadingDepth { get { return WadingValue; } }

        public Boat BoardedBoat { get { return BoatValue; } }

        public bool TryGetClimbSurface(Vec3 origin, Vec3 forward, out ClimbSurface surface)
        {
            surface = ClimbSurfaceValue;
            return HasClimbSurface;
        }

        /// <summary>Places a vertical wall facing the given direction in front of the pawn.</summary>
        public void SetWall(Vec3 outwardNormal)
        {
            HasClimbSurface = true;

            ClimbSurface surface = new ClimbSurface();
            surface.Normal = outwardNormal.Normalized;
            surface.Point = PositionValue + (-outwardNormal.Normalized * 0.5f);
            surface.IsClimbable = true;
            ClimbSurfaceValue = surface;
        }

        /// <summary>Puts the pawn in deep water.</summary>
        public void SetSwimming(float depth)
        {
            SubmersionDepthValue = depth;
            GroundedValue = false;
            WadingValue = false;
        }

        /// <summary>Puts the pawn in the air at the given clearance.</summary>
        public void SetAirborne(float heightAboveGround)
        {
            GroundedValue = false;
            HeightAboveGroundValue = heightAboveGround;
        }
    }
}
