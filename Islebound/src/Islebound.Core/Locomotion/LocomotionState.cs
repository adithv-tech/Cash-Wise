namespace Islebound.Core.Locomotion
{
    /// <summary>
    /// The modular pawn states required by the GDD.
    ///
    /// Note there is deliberately no separate "Falling" state: <see cref="Walking"/> owns both
    /// grounded and airborne ground-locomotion (it applies gravity and air control), which is what
    /// lets a player jump off a cliff and deploy the glider from the same state without a
    /// one-frame intermediate that would swallow the input.
    /// </summary>
    public enum LocomotionState
    {
        Walking = 0,
        Sprinting,
        Climbing,
        Gliding,
        Swimming,
        Sailing
    }
}
