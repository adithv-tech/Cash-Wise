using Islebound.Core.Maths;

namespace Islebound.Core.Locomotion
{
    /// <summary>
    /// Surface swimming and diving. Breath is tracked on the motor (so it survives a brief
    /// transition through another state) and the Tide Stone relic both extends it and makes the
    /// player markedly faster in the water.
    /// </summary>
    public sealed class SwimmingState : ILocomotionState
    {
        public LocomotionState Id { get { return LocomotionState.Swimming; } }

        public float ActivityHungerMultiplier { get { return 1.6f; } }

        public void OnEnter(CharacterMotor motor, LocomotionState previous)
        {
            // Water kills fall speed rather than carrying it to the sea bed.
            Vec3 velocity = motor.Velocity;
            velocity.Y = MathUtil.Max(velocity.Y, -2f);
            motor.Velocity = velocity;
        }

        public void OnExit(CharacterMotor motor, LocomotionState next) { }

        public LocomotionState Tick(CharacterMotor motor, float deltaSeconds, MovementIntent intent)
        {
            LocomotionConfig config = motor.Config;
            float depth = motor.Probe.SubmersionDepth;

            // Hysteresis against the entry depth: wading out of the surf must not oscillate.
            if (depth <= config.SwimExitDepth && (motor.Probe.IsGrounded || motor.Probe.IsInWadingDepth))
            {
                return LocomotionState.Walking;
            }

            float speed = config.SwimSurfaceSpeed * motor.Abilities.SwimSpeedMultiplier;
            Vec3 velocity = intent.WorldMoveDirection() * speed;

            if (intent.DiveHeld)
            {
                velocity.Y = -config.SwimDiveSpeed;
            }
            else if (depth > 0f)
            {
                // Buoyancy: rise toward the surface, faster the deeper the player is.
                velocity.Y = MathUtil.Min(config.SwimDiveSpeed, depth * 1.5f);
            }
            else
            {
                velocity.Y = 0f;
            }

            motor.Velocity = velocity;

            // Treading water is cheaper than swimming hard.
            float effort = intent.HasMoveInput || intent.DiveHeld ? 1f : 0.35f;
            motor.RequestStamina(config.SwimStaminaPerSecond * effort * deltaSeconds);

            return Id;
        }
    }
}
