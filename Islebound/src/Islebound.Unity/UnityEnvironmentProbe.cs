using Islebound.Core.Locomotion;
using Islebound.Core.Maths;
using Islebound.Core.World;
using UnityEngine;

namespace Islebound.Unity
{
    /// <summary>
    /// The engine half of <see cref="IEnvironmentProbe"/>: turns Unity's physics queries into the
    /// plain values the core state machine reasons about. Everything expensive is sampled once
    /// per frame in <see cref="Sample"/> and cached, so a state asking the same question three
    /// times does not cost three raycasts.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class UnityEnvironmentProbe : MonoBehaviour, IEnvironmentProbe
    {
        [Header("Climbing")]
        [SerializeField] private LayerMask climbableLayers = ~0;
        [SerializeField] private float climbRayLength = 0.9f;
        [SerializeField] private float climbRayHeight = 1.1f;

        [Header("Ground")]
        [SerializeField] private LayerMask groundLayers = ~0;
        [SerializeField] private float groundRayLength = 200f;

        [Header("Water")]
        [SerializeField] private float seaLevel;
        [SerializeField] private float headHeight = 1.7f;
        [SerializeField] private float wadingDepth = 0.9f;

        private CharacterController controller;
        private ClimbSurface cachedClimbSurface;
        private bool hasCachedClimbSurface;
        private float cachedHeightAboveGround;

        /// <summary>Set by the interaction layer when a torch or lantern is equipped and lit.</summary>
        public bool HasLightSource { get; set; }

        /// <summary>Set by the biome volume the player is standing in.</summary>
        public Biome CurrentBiome { get; set; }

        /// <summary>Assigned by the boat's helm trigger while the player is at the wheel.</summary>
        public Boat BoardedBoat { get; set; }

        public Vec3 Position { get { return transform.position.ToCore(); } }

        public bool IsGrounded { get { return controller != null && controller.isGrounded; } }

        public Vec3 GroundNormal { get; private set; }

        public float HeightAboveGround { get { return cachedHeightAboveGround; } }

        public float SubmersionDepth
        {
            get { return seaLevel - (transform.position.y + headHeight); }
        }

        public bool IsInWadingDepth
        {
            get
            {
                float depth = seaLevel - transform.position.y;
                return depth > 0f && depth <= wadingDepth;
            }
        }

        public bool TryGetClimbSurface(Vec3 origin, Vec3 forward, out ClimbSurface surface)
        {
            surface = cachedClimbSurface;
            return hasCachedClimbSurface;
        }

        /// <summary>
        /// Refreshes the cached queries. Call once per frame from the driver, before the motor
        /// ticks, so every state sees a consistent snapshot of the world.
        /// </summary>
        public void Sample(Vector3 facing)
        {
            GroundNormal = Vector3.up.ToCore();
            cachedHeightAboveGround = 0f;
            hasCachedClimbSurface = false;

            RaycastHit hit;

            // Surface-normal raycast for climbing, cast from chest height along the facing.
            Vector3 climbOrigin = transform.position + (Vector3.up * climbRayHeight);
            if (facing.sqrMagnitude > 0.0001f
                && Physics.Raycast(
                    climbOrigin, facing.normalized, out hit, climbRayLength,
                    climbableLayers, QueryTriggerInteraction.Ignore))
            {
                ClimbSurface found = new ClimbSurface();
                found.Point = hit.point.ToCore();
                found.Normal = hit.normal.ToCore();

                // A surface tagged "Unclimbable" reads as solid but refuses a grip — polished ruin
                // stone and sheer ice use this.
                found.IsClimbable = !hit.collider.CompareTag("Unclimbable");

                cachedClimbSurface = found;
                hasCachedClimbSurface = found.IsClimbable;
            }

            if (Physics.Raycast(
                transform.position + (Vector3.up * 0.1f), Vector3.down, out hit, groundRayLength,
                groundLayers, QueryTriggerInteraction.Ignore))
            {
                GroundNormal = hit.normal.ToCore();
                cachedHeightAboveGround = Mathf.Max(0f, hit.distance - 0.1f);
            }
            else
            {
                // Nothing below within range: treat it as a long drop so the glider will deploy.
                cachedHeightAboveGround = groundRayLength;
            }
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            GroundNormal = Vector3.up.ToCore();
            CurrentBiome = Biome.CoastalBeach;
        }
    }
}
