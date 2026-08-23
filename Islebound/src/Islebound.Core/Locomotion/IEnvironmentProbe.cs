using Islebound.Core.Maths;
using Islebound.Core.World;

namespace Islebound.Core.Locomotion
{
    /// <summary>Result of the surface-normal raycast used to decide whether a wall is climbable.</summary>
    public struct ClimbSurface
    {
        /// <summary>Contact point on the wall.</summary>
        public Vec3 Point;

        /// <summary>Outward surface normal at the contact point.</summary>
        public Vec3 Normal;

        /// <summary>False for materials flagged unclimbable (polished ruin stone, sheer ice).</summary>
        public bool IsClimbable;

        /// <summary>
        /// 0 on flat ground, 1 on a vertical wall, up to 2 on a fully inverted overhang.
        /// Derived from the normal, and what the climbing drain scales on.
        /// </summary>
        public float Steepness
        {
            get { return MathUtil.Clamp(1f - Vec3.Dot(Normal.Normalized, Vec3.Up), 0f, 2f); }
        }
    }

    /// <summary>
    /// Everything the state machine needs to ask of the physical world. The engine implements
    /// this with raycasts and volume queries; tests implement it with a stub, which is what makes
    /// the whole locomotion system verifiable without an engine running.
    /// </summary>
    public interface IEnvironmentProbe
    {
        /// <summary>Character position, in world space.</summary>
        Vec3 Position { get; }

        bool IsGrounded { get; }

        /// <summary>Normal of the surface underfoot; <see cref="Vec3.Up"/> when airborne.</summary>
        Vec3 GroundNormal { get; }

        /// <summary>
        /// Metres of clear drop below the character, or a large value over a bottomless gap.
        /// The glider refuses to deploy below <see cref="LocomotionConfig.GlideDeployMinimumHeight"/>.
        /// </summary>
        float HeightAboveGround { get; }

        /// <summary>Biome at the current position, driving the survival hazard multipliers.</summary>
        Biome CurrentBiome { get; }

        /// <summary>True when a lit torch or lantern is equipped.</summary>
        bool HasLightSource { get; }

        /// <summary>
        /// Depth of the character's head below the water surface: 0 or less when in the air,
        /// positive when submerged. Drives swim entry and the breath meter.
        /// </summary>
        float SubmersionDepth { get; }

        /// <summary>True when standing on the sea bed in water shallow enough to wade.</summary>
        bool IsInWadingDepth { get; }

        /// <summary>
        /// Surface-normal raycast ahead of the character. Returns false when nothing climbable
        /// is within reach.
        /// </summary>
        bool TryGetClimbSurface(Vec3 origin, Vec3 forward, out ClimbSurface surface);

        /// <summary>The boat whose helm the player is currently at, or null when on foot.</summary>
        Boat BoardedBoat { get; }
    }
}
