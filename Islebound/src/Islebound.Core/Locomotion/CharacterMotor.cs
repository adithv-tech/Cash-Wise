using System;
using System.Collections.Generic;
using Islebound.Core.Data;
using Islebound.Core.Maths;
using Islebound.Core.Progression;
using Islebound.Core.Survival;
using Islebound.Core.World;

namespace Islebound.Core.Locomotion
{
    /// <summary>
    /// The 3rd-person pawn controller: a modular state machine over Walking, Sprinting, Climbing,
    /// Gliding, Swimming, and Sailing.
    ///
    /// The motor owns cross-frame data (velocity, breath, the grabbed wall, glide heading) and the
    /// shared services; the states own the rules. It produces a desired <see cref="Velocity"/> and
    /// a stamina bill for the frame — it never moves a transform itself, so the Unity adapter is
    /// free to resolve the motion through a CharacterController and feed the result back.
    ///
    /// Stamina is *requested*, not spent: every state adds to <see cref="StaminaSpendThisFrame"/>
    /// and <see cref="Vitals"/> applies it once, so biome and buff multipliers land in exactly one
    /// place and two states can never double-charge the player in a single frame.
    /// </summary>
    public sealed class CharacterMotor
    {
        private readonly Dictionary<LocomotionState, ILocomotionState> states =
            new Dictionary<LocomotionState, ILocomotionState>();

        public CharacterMotor(
            PlayerState player,
            Vitals vitals,
            IEnvironmentProbe probe,
            IslandWorld world,
            AbilityLoadout abilities)
            : this(player, vitals, probe, world, abilities, new LocomotionConfig())
        {
        }

        public CharacterMotor(
            PlayerState player,
            Vitals vitals,
            IEnvironmentProbe probe,
            IslandWorld world,
            AbilityLoadout abilities,
            LocomotionConfig config)
        {
            if (player == null) { throw new ArgumentNullException("player"); }
            if (vitals == null) { throw new ArgumentNullException("vitals"); }
            if (probe == null) { throw new ArgumentNullException("probe"); }
            if (world == null) { throw new ArgumentNullException("world"); }
            if (abilities == null) { throw new ArgumentNullException("abilities"); }

            Player = player;
            Vitals = vitals;
            Probe = probe;
            World = world;
            Abilities = abilities;
            Config = config ?? new LocomotionConfig();

            Register(new WalkingState());
            Register(new SprintingState());
            Register(new ClimbingState());
            Register(new GlidingState());
            Register(new SwimmingState());
            Register(new SailingState());

            Current = LocomotionState.Walking;
            Breath = MaxBreath;
        }

        /// <summary>Raised on every state change, for animation graphs, audio, and telemetry.</summary>
        public event Action<LocomotionState, LocomotionState> StateChanged;

        public PlayerState Player { get; private set; }

        public Vitals Vitals { get; private set; }

        public IEnvironmentProbe Probe { get; private set; }

        public IslandWorld World { get; private set; }

        public AbilityLoadout Abilities { get; private set; }

        public LocomotionConfig Config { get; private set; }

        public LocomotionState Current { get; private set; }

        /// <summary>Desired world-space velocity for this frame, in m/s.</summary>
        public Vec3 Velocity { get; set; }

        /// <summary>Seconds the player has been in the current state; drives animation blends.</summary>
        public float TimeInState { get; private set; }

        /// <summary>Stamina the states asked for this frame, before biome and buff modifiers.</summary>
        public float StaminaSpendThisFrame { get; private set; }

        /// <summary>Remaining underwater breath in seconds.</summary>
        public float Breath { get; set; }

        public float MaxBreath
        {
            get { return Config.BaseBreathSeconds + Abilities.BonusBreathSeconds; }
        }

        public bool IsDrowning { get { return Breath <= 0f && Probe.SubmersionDepth > 0f; } }

        /// <summary>The wall currently gripped; only meaningful in <see cref="LocomotionState.Climbing"/>.</summary>
        public ClimbSurface GrabbedSurface { get; set; }

        /// <summary>Heading held by the glider, decoupled from the camera so the player can look around.</summary>
        public float GlideHeadingDegrees { get; set; }

        /// <summary>The helm the player is at, or null on foot.</summary>
        public Boat ActiveBoat { get; private set; }

        /// <summary>
        /// Set while a state has just released a wall or folded the glider, so the same held
        /// button does not immediately re-enter the state it was used to leave.
        /// </summary>
        public float ReentryLockoutSeconds { get; set; }

        public ILocomotionState CurrentBehaviour { get { return states[Current]; } }

        /// <summary>Replaces a state's behaviour, e.g. a mod or a scripted sequence.</summary>
        public void Register(ILocomotionState state)
        {
            if (state != null)
            {
                states[state.Id] = state;
            }
        }

        public void Tick(float deltaSeconds, MovementIntent intent)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            StaminaSpendThisFrame = 0f;
            TimeInState += deltaSeconds;
            ReentryLockoutSeconds = MathUtil.Max(0f, ReentryLockoutSeconds - deltaSeconds);

            TickBreath(deltaSeconds);

            // Boarding and deep water override whatever the pawn thought it was doing.
            LocomotionState next = EvaluateGlobalTransitions(intent);
            if (next == Current)
            {
                next = states[Current].Tick(this, deltaSeconds, intent);
            }

            if (next != Current)
            {
                TransitionTo(next);

                // Give the new state its first frame immediately so entering it is never a
                // dead frame of no movement.
                LocomotionState afterEntry = states[Current].Tick(this, deltaSeconds, intent);
                if (afterEntry != Current)
                {
                    TransitionTo(afterEntry);
                }
            }
        }

        /// <summary>States call this instead of touching stamina directly.</summary>
        public void RequestStamina(float amount)
        {
            if (amount > 0f)
            {
                StaminaSpendThisFrame += amount;
            }
        }

        /// <summary>
        /// True when the player has the headroom to start a stamina-gated action. Exhaustion
        /// latches until stamina recovers, which is what stops sprint from stuttering at empty.
        /// </summary>
        public bool CanStartStaminaAction(float minimumStamina)
        {
            return !Vitals.IsExhausted && Vitals.Stamina > minimumStamina;
        }

        /// <summary>Composes the survival input for this frame from the motor and the probe.</summary>
        public VitalsTickInput BuildVitalsInput()
        {
            VitalsTickInput input = VitalsTickInput.Default;
            input.Biome = Probe.CurrentBiome;
            input.Weather = World.CurrentWeather;
            input.ActivityHungerMultiplier = CurrentBehaviour.ActivityHungerMultiplier;
            input.StaminaSpendThisFrame = StaminaSpendThisFrame;
            input.IsIdle = StaminaSpendThisFrame <= 0f && Velocity.SqrMagnitude < 0.05f;
            input.HasLightSource = Probe.HasLightSource;
            input.IsDrowning = IsDrowning;
            return input;
        }

        /// <summary>Forces a state; used by cutscenes, respawns, and the save system.</summary>
        public void ForceState(LocomotionState state)
        {
            TransitionTo(state);
        }

        internal void SetActiveBoat(Boat boat)
        {
            ActiveBoat = boat;
        }

        /// <summary>Applies gravity with a terminal-velocity clamp. Shared by walking and swimming.</summary>
        internal void ApplyGravity(float deltaSeconds)
        {
            Vec3 velocity = Velocity;
            velocity.Y = MathUtil.Max(
                Config.TerminalVelocity, velocity.Y + (Config.Gravity * deltaSeconds));
            Velocity = velocity;
        }

        private void TickBreath(float deltaSeconds)
        {
            if (Probe.SubmersionDepth > 0f)
            {
                Breath = MathUtil.Max(0f, Breath - deltaSeconds);
            }
            else
            {
                // Surfacing refills fast — the tension is in the dive, not in waiting on a beach.
                Breath = MathUtil.Clamp(Breath + (deltaSeconds * 4f), 0f, MaxBreath);
            }
        }

        private LocomotionState EvaluateGlobalTransitions(MovementIntent intent)
        {
            Boat boat = Probe.BoardedBoat;

            if (boat != null && Current != LocomotionState.Sailing && !intent.DismountPressed)
            {
                SetActiveBoat(boat);
                return LocomotionState.Sailing;
            }

            if (Current == LocomotionState.Sailing)
            {
                // Sailing exits are the sailing state's own business.
                return Current;
            }

            if (Probe.SubmersionDepth >= Config.SwimEntryDepth && Current != LocomotionState.Swimming)
            {
                return LocomotionState.Swimming;
            }

            return Current;
        }

        private void TransitionTo(LocomotionState next)
        {
            if (next == Current || !states.ContainsKey(next))
            {
                return;
            }

            LocomotionState previous = Current;
            states[previous].OnExit(this, next);
            Current = next;
            TimeInState = 0f;
            states[next].OnEnter(this, previous);

            if (StateChanged != null)
            {
                StateChanged(previous, next);
            }
        }
    }
}
