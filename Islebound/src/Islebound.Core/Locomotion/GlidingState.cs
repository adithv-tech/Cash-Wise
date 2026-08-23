using Islebound.Core.Maths;

namespace Islebound.Core.Locomotion
{
    /// <summary>
    /// Glider flight: an aerial decay vector with pitch and yaw control.
    ///
    /// Pitch trades altitude for speed on a single curve — nose up flares to the minimum sink
    /// rate at the cost of airspeed, nose down dives fast and loses height quickly. Yaw is held
    /// by the glider itself rather than the camera, so the player can look around mid-flight
    /// without turning. Tail winds extend the glide; the Wind Harness relic flattens it further.
    /// </summary>
    public sealed class GlidingState : ILocomotionState
    {
        /// <summary>Pitch range mapped onto the dive/flare curve.</summary>
        private const float PitchRangeDegrees = 45f;

        public LocomotionState Id { get { return LocomotionState.Gliding; } }

        public float ActivityHungerMultiplier { get { return 1.4f; } }

        public void OnEnter(CharacterMotor motor, LocomotionState previous)
        {
            // Open on the current heading so deploying does not snap the player sideways.
            Vec3 heading = motor.Velocity.Flat;
            motor.GlideHeadingDegrees = heading.SqrMagnitude > MathUtil.Epsilon
                ? YawOf(heading)
                : motor.Player.FacingYawDegrees;
        }

        public void OnExit(CharacterMotor motor, LocomotionState next)
        {
            motor.ReentryLockoutSeconds = 0.3f;
        }

        public LocomotionState Tick(CharacterMotor motor, float deltaSeconds, MovementIntent intent)
        {
            LocomotionConfig config = motor.Config;

            if (motor.Probe.IsGrounded || intent.DismountPressed || !intent.GlideHeld)
            {
                return LocomotionState.Walking;
            }

            if (motor.Vitals.Stamina <= 0f)
            {
                // Arms give out; the canopy folds and the player drops.
                return LocomotionState.Walking;
            }

            // Yaw: stick left/right banks the glider.
            Vec3 axis = intent.ClampedMoveAxis;
            motor.GlideHeadingDegrees = MathUtil.Repeat(
                motor.GlideHeadingDegrees + (axis.X * config.GlideTurnRateDegreesPerSecond * deltaSeconds),
                360f);

            Vec3 forward = DirectionOf(motor.GlideHeadingDegrees);

            // Pitch: 0 = full flare, 0.5 = level, 1 = full dive.
            float dive = MathUtil.Clamp01(
                (intent.CameraPitchDegrees + PitchRangeDegrees) / (PitchRangeDegrees * 2f));

            float descent = MathUtil.Lerp(
                config.GlideMinDescentRate, config.GlideDescentRate * 2.5f, dive)
                * motor.Abilities.GlideDescentMultiplier;

            float forwardSpeed = MathUtil.Lerp(
                config.GlideForwardSpeed * 0.6f, config.GlideMaxDiveSpeed, dive)
                * motor.Abilities.GlideSpeedMultiplier;

            // A tailwind carries the glider further; a headwind eats into the glide.
            float windAssist = motor.World.Wind.AlignmentWith(forward)
                * motor.World.Wind.Speed
                * config.GlideWindAssist;

            forwardSpeed = MathUtil.Max(0f, forwardSpeed + windAssist);

            Vec3 velocity = forward * forwardSpeed;
            velocity.Y = -descent;
            motor.Velocity = velocity;

            motor.Player.FacingYawDegrees = motor.GlideHeadingDegrees;
            motor.RequestStamina(config.GlideStaminaPerSecond * deltaSeconds);

            return Id;
        }

        private static float YawOf(Vec3 direction)
        {
            return (float)System.Math.Atan2(direction.X, direction.Z) * MathUtil.Rad2Deg;
        }

        private static Vec3 DirectionOf(float yawDegrees)
        {
            float yaw = yawDegrees * MathUtil.Deg2Rad;
            return new Vec3((float)System.Math.Sin(yaw), 0f, (float)System.Math.Cos(yaw));
        }
    }
}
