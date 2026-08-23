using Islebound.Core.Maths;

namespace Islebound.Core.Locomotion
{
    /// <summary>
    /// Helm control. The state does no physics of its own — it translates input into sail trim
    /// and rudder and hands the frame to <see cref="Boat"/>, which applies the wind model. That
    /// split means an unmanned boat drifting on the same wind uses identical code.
    /// </summary>
    public sealed class SailingState : ILocomotionState
    {
        public LocomotionState Id { get { return LocomotionState.Sailing; } }

        /// <summary>Standing at a helm is barely more work than standing still.</summary>
        public float ActivityHungerMultiplier { get { return 0.7f; } }

        public void OnEnter(CharacterMotor motor, LocomotionState previous)
        {
            if (motor.ActiveBoat == null)
            {
                motor.SetActiveBoat(motor.Probe.BoardedBoat);
            }
        }

        public void OnExit(CharacterMotor motor, LocomotionState next)
        {
            motor.SetActiveBoat(null);
            motor.ReentryLockoutSeconds = motor.Config.BoatBoardingTimeoutSeconds;
        }

        public LocomotionState Tick(CharacterMotor motor, float deltaSeconds, MovementIntent intent)
        {
            Boat boat = motor.ActiveBoat;
            if (boat == null || intent.DismountPressed || motor.Probe.BoardedBoat == null)
            {
                motor.Velocity = Vec3.Zero;
                return LocomotionState.Walking;
            }

            Vec3 axis = intent.ClampedMoveAxis;
            boat.Tick(deltaSeconds, axis.Z, axis.X, motor.World.Wind, motor.World.WaveHeight);

            // The player rides the hull: report the boat's motion as the pawn's velocity so the
            // camera, animation, and any collision resolution downstream all agree.
            motor.Velocity = boat.Forward * boat.Speed;
            motor.Player.Position = boat.Position;
            motor.Player.FacingYawDegrees = boat.HeadingDegrees;

            return Id;
        }
    }
}
