using Islebound.Core.Maths;

namespace Islebound.Core.Locomotion
{
    /// <summary>Movement shared by walking and sprinting, so the two states differ only in tuning.</summary>
    internal static class GroundMovement
    {
        /// <summary>
        /// Accelerates the horizontal velocity toward the requested direction and applies gravity.
        /// Airborne control uses a much lower acceleration, which keeps jumps committal.
        /// </summary>
        public static void Move(CharacterMotor motor, float deltaSeconds, MovementIntent intent, float speed)
        {
            LocomotionConfig config = motor.Config;
            bool grounded = motor.Probe.IsGrounded;

            Vec3 desired = intent.WorldMoveDirection() * speed;
            Vec3 velocity = motor.Velocity;
            Vec3 horizontal = velocity.Flat;

            float acceleration = grounded ? config.GroundAcceleration : config.AirAcceleration;
            horizontal = Vec3.MoveTowards(horizontal, desired, acceleration * deltaSeconds);

            velocity.X = horizontal.X;
            velocity.Z = horizontal.Z;
            motor.Velocity = velocity;

            if (grounded && velocity.Y < 0f)
            {
                // Small downward bias keeps the capsule pinned to slopes instead of skipping.
                velocity = motor.Velocity;
                velocity.Y = -2f;
                motor.Velocity = velocity;
            }
            else
            {
                motor.ApplyGravity(deltaSeconds);
            }
        }

        /// <summary>Shared transition checks for the two grounded states.</summary>
        public static LocomotionState EvaluateShared(
            CharacterMotor motor, MovementIntent intent, LocomotionState fallback)
        {
            LocomotionConfig config = motor.Config;

            if (motor.ReentryLockoutSeconds <= 0f && intent.ClimbHeld && !motor.Vitals.IsExhausted)
            {
                ClimbSurface surface;
                Vec3 facing = intent.HasMoveInput ? intent.WorldMoveDirection() : Forward(intent);
                if (motor.Probe.TryGetClimbSurface(motor.Probe.Position, facing, out surface)
                    && surface.IsClimbable)
                {
                    motor.GrabbedSurface = surface;
                    return LocomotionState.Climbing;
                }
            }

            bool airborne = !motor.Probe.IsGrounded;
            if (airborne
                && intent.GlideHeld
                && motor.Abilities.CanGlide
                && motor.ReentryLockoutSeconds <= 0f
                && motor.Velocity.Y < 0f
                && motor.Probe.HeightAboveGround >= config.GlideDeployMinimumHeight
                && motor.CanStartStaminaAction(0f))
            {
                return LocomotionState.Gliding;
            }

            return fallback;
        }

        /// <summary>Camera-forward on the horizontal plane, used when there is no move input.</summary>
        public static Vec3 Forward(MovementIntent intent)
        {
            float yaw = intent.CameraYawDegrees * MathUtil.Deg2Rad;
            return new Vec3((float)System.Math.Sin(yaw), 0f, (float)System.Math.Cos(yaw));
        }

        /// <summary>Jump handling, shared so sprint-jumping costs the same as a standing jump.</summary>
        public static void TryJump(CharacterMotor motor, MovementIntent intent)
        {
            if (!intent.JumpPressed || !motor.Probe.IsGrounded)
            {
                return;
            }

            if (!motor.CanStartStaminaAction(motor.Config.JumpStaminaCost))
            {
                return;
            }

            motor.RequestStamina(motor.Config.JumpStaminaCost);

            Vec3 velocity = motor.Velocity;
            velocity.Y = motor.Config.JumpVelocity;
            motor.Velocity = velocity;
        }
    }

    /// <summary>
    /// Default grounded state. Also owns airborne ground-locomotion (jumping, falling, air
    /// control), so the glider can be deployed straight out of a jump.
    /// </summary>
    public sealed class WalkingState : ILocomotionState
    {
        public LocomotionState Id { get { return LocomotionState.Walking; } }

        public float ActivityHungerMultiplier { get { return 1f; } }

        public void OnEnter(CharacterMotor motor, LocomotionState previous) { }

        public void OnExit(CharacterMotor motor, LocomotionState next) { }

        public LocomotionState Tick(CharacterMotor motor, float deltaSeconds, MovementIntent intent)
        {
            GroundMovement.TryJump(motor, intent);
            GroundMovement.Move(motor, deltaSeconds, intent, motor.Config.WalkSpeed);

            LocomotionState shared = GroundMovement.EvaluateShared(motor, intent, Id);
            if (shared != Id)
            {
                return shared;
            }

            if (intent.SprintHeld
                && intent.HasMoveInput
                && motor.Probe.IsGrounded
                && motor.CanStartStaminaAction(motor.Config.SprintMinimumStamina))
            {
                return LocomotionState.Sprinting;
            }

            return Id;
        }
    }

    /// <summary>Sustained run. Costs stamina every frame and drops back to walking the moment
    /// the input, the ground, or the stamina runs out.</summary>
    public sealed class SprintingState : ILocomotionState
    {
        public LocomotionState Id { get { return LocomotionState.Sprinting; } }

        public float ActivityHungerMultiplier { get { return 1.9f; } }

        public void OnEnter(CharacterMotor motor, LocomotionState previous) { }

        public void OnExit(CharacterMotor motor, LocomotionState next) { }

        public LocomotionState Tick(CharacterMotor motor, float deltaSeconds, MovementIntent intent)
        {
            GroundMovement.TryJump(motor, intent);
            GroundMovement.Move(motor, deltaSeconds, intent, motor.Config.SprintSpeed);
            motor.RequestStamina(motor.Config.SprintStaminaPerSecond * deltaSeconds);

            LocomotionState shared = GroundMovement.EvaluateShared(motor, intent, Id);
            if (shared != Id)
            {
                return shared;
            }

            bool outOfBreath = motor.Vitals.IsExhausted || motor.Vitals.Stamina <= 0f;
            if (!intent.SprintHeld || !intent.HasMoveInput || outOfBreath)
            {
                return LocomotionState.Walking;
            }

            // Sprinting survives a stride's worth of airtime, but not a real fall.
            if (!motor.Probe.IsGrounded && motor.Probe.HeightAboveGround > 1.5f)
            {
                return LocomotionState.Walking;
            }

            return Id;
        }
    }
}
