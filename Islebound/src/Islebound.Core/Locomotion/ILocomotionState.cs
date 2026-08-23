namespace Islebound.Core.Locomotion
{
    /// <summary>
    /// One pawn state. States are stateless-ish singletons owned by the motor: any data that
    /// must persist across frames (breath, glide heading) lives on the motor, so states can be
    /// swapped or reordered without losing it.
    /// </summary>
    public interface ILocomotionState
    {
        LocomotionState Id { get; }

        /// <summary>
        /// Activity cost fed to the hunger model — the GDD's "rate scales with action complexity".
        /// </summary>
        float ActivityHungerMultiplier { get; }

        void OnEnter(CharacterMotor motor, LocomotionState previous);

        void OnExit(CharacterMotor motor, LocomotionState next);

        /// <summary>
        /// Advances the state and returns the state that should be active next frame.
        /// Returning <see cref="Id"/> stays put; the motor handles the exit/enter pair otherwise.
        /// </summary>
        LocomotionState Tick(CharacterMotor motor, float deltaSeconds, MovementIntent intent);
    }
}
