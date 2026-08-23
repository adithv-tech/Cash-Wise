using Islebound.Core.Maths;

namespace Islebound.Core.Locomotion
{
    /// <summary>
    /// Surface-normal climbing. Any geometry the probe reports as climbable can be scaled;
    /// stamina drains continuously and scales with how steep the surface is, so a gentle slab is
    /// nearly free while an inverted overhang empties the bar in seconds.
    /// </summary>
    public sealed class ClimbingState : ILocomotionState
    {
        public LocomotionState Id { get { return LocomotionState.Climbing; } }

        public float ActivityHungerMultiplier { get { return 2.2f; } }

        public void OnEnter(CharacterMotor motor, LocomotionState previous)
        {
            // Kill inherited momentum so grabbing a wall mid-fall does not fling the player up it.
            motor.Velocity = Vec3.Zero;
        }

        public void OnExit(CharacterMotor motor, LocomotionState next)
        {
            // Brief lockout so the still-held climb button cannot re-grab the wall being let go of.
            motor.ReentryLockoutSeconds = 0.35f;
        }

        public LocomotionState Tick(CharacterMotor motor, float deltaSeconds, MovementIntent intent)
        {
            if (intent.DismountPressed || !intent.ClimbHeld)
            {
                PushOff(motor);
                return LocomotionState.Walking;
            }

            ClimbSurface surface;
            Vec3 intoWall = -motor.GrabbedSurface.Normal;
            if (!motor.Probe.TryGetClimbSurface(motor.Probe.Position, intoWall, out surface)
                || !surface.IsClimbable)
            {
                // Nothing left to hold: topping out over a ledge is a mount, anything else is a drop.
                if (intent.MoveAxis.Z > 0.1f)
                {
                    MountLedge(motor);
                }

                return LocomotionState.Walking;
            }

            motor.GrabbedSurface = surface;

            if (motor.Vitals.Stamina <= 0f)
            {
                // Grip fails. The player peels off the wall and falls.
                motor.Velocity = surface.Normal.Normalized * 1.5f;
                return LocomotionState.Walking;
            }

            Vec3 axis = intent.ClampedMoveAxis;
            Vec3 up = Vec3.ProjectOnPlane(Vec3.Up, surface.Normal).Normalized;
            Vec3 right = Vec3.Cross(Vec3.Up, surface.Normal).Normalized;

            Vec3 movement = ((up * axis.Z) + (right * axis.X)) * motor.Config.ClimbSpeed;

            // Constant pull into the wall keeps the capsule attached around convex corners.
            motor.Velocity = movement + (-surface.Normal.Normalized * 0.5f);

            motor.RequestStamina(DrainFor(motor, surface, axis) * deltaSeconds);

            // Climbing down onto solid ground simply ends the climb.
            if (motor.Probe.IsGrounded && axis.Z < 0f)
            {
                return LocomotionState.Walking;
            }

            return Id;
        }

        /// <summary>
        /// Hold cost plus movement cost, both scaled by steepness: 0 is flat, 1 vertical,
        /// 2 fully inverted.
        /// </summary>
        private static float DrainFor(CharacterMotor motor, ClimbSurface surface, Vec3 axis)
        {
            LocomotionConfig config = motor.Config;

            float steepness = MathUtil.Clamp(surface.Steepness, 0f, 2f);
            float multiplier = MathUtil.Lerp(
                config.ClimbDrainAtGentleIncline, config.ClimbDrainAtOverhang, steepness * 0.5f);

            float drain = config.ClimbHoldStaminaPerSecond;
            float effort = axis.Magnitude;
            if (effort > 0f)
            {
                // Hauling upward costs more than traversing sideways.
                float upwardBias = axis.Z > 0f ? 1f : 0.6f;
                drain += config.ClimbMoveStaminaPerSecond * effort * upwardBias;
            }

            return drain * multiplier;
        }

        private static void PushOff(CharacterMotor motor)
        {
            motor.Velocity = motor.GrabbedSurface.Normal.Normalized * 2f;
        }

        private static void MountLedge(CharacterMotor motor)
        {
            Vec3 velocity = -motor.GrabbedSurface.Normal.Normalized * 1.5f;
            velocity.Y = motor.Config.ClimbLedgeMountBoost;
            motor.Velocity = velocity;
        }
    }
}
