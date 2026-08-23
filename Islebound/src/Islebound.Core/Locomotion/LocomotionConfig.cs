namespace Islebound.Core.Locomotion
{
    /// <summary>Every locomotion tuning value in one authorable block.</summary>
    public sealed class LocomotionConfig
    {
        public LocomotionConfig()
        {
            WalkSpeed = 4.2f;
            SprintSpeed = 7.4f;
            GroundAcceleration = 28f;
            AirAcceleration = 6f;
            Gravity = -22f;
            JumpVelocity = 7.2f;
            TerminalVelocity = -55f;

            SprintStaminaPerSecond = 9f;
            SprintMinimumStamina = 5f;
            JumpStaminaCost = 6f;

            ClimbSpeed = 2.1f;
            ClimbHoldStaminaPerSecond = 1.6f;
            ClimbMoveStaminaPerSecond = 7.5f;
            ClimbDrainAtGentleIncline = 0.45f;
            ClimbDrainAtOverhang = 2.4f;
            ClimbGrabRange = 0.9f;
            ClimbLedgeMountBoost = 3.5f;

            GlideForwardSpeed = 11f;
            GlideDescentRate = 3.2f;
            GlideMinDescentRate = 1.1f;
            GlideMaxDiveSpeed = 24f;
            GlideTurnRateDegreesPerSecond = 110f;
            GlideStaminaPerSecond = 4.5f;
            GlideDeployMinimumHeight = 2.5f;
            GlideWindAssist = 0.35f;

            SwimSurfaceSpeed = 3.1f;
            SwimDiveSpeed = 2.4f;
            SwimStaminaPerSecond = 2.8f;
            SwimEntryDepth = 1.3f;
            SwimExitDepth = 0.9f;
            BaseBreathSeconds = 12f;

            BoatBoardingTimeoutSeconds = 0.25f;
        }

        public float WalkSpeed { get; set; }
        public float SprintSpeed { get; set; }
        public float GroundAcceleration { get; set; }
        public float AirAcceleration { get; set; }
        public float Gravity { get; set; }
        public float JumpVelocity { get; set; }
        public float TerminalVelocity { get; set; }

        public float SprintStaminaPerSecond { get; set; }

        /// <summary>Sprinting refuses to start below this, so it cannot be spammed at empty.</summary>
        public float SprintMinimumStamina { get; set; }

        public float JumpStaminaCost { get; set; }

        public float ClimbSpeed { get; set; }

        /// <summary>Drain while hanging still on a wall.</summary>
        public float ClimbHoldStaminaPerSecond { get; set; }

        /// <summary>Additional drain while actively moving up or across the wall.</summary>
        public float ClimbMoveStaminaPerSecond { get; set; }

        /// <summary>Drain multiplier on a barely-inclined slope.</summary>
        public float ClimbDrainAtGentleIncline { get; set; }

        /// <summary>Drain multiplier hanging from a fully inverted overhang.</summary>
        public float ClimbDrainAtOverhang { get; set; }

        /// <summary>How far ahead the climb raycast reaches.</summary>
        public float ClimbGrabRange { get; set; }

        /// <summary>Upward pop applied when topping out over a ledge.</summary>
        public float ClimbLedgeMountBoost { get; set; }

        public float GlideForwardSpeed { get; set; }

        /// <summary>Descent rate flying level.</summary>
        public float GlideDescentRate { get; set; }

        /// <summary>Descent rate with the nose pulled all the way up.</summary>
        public float GlideMinDescentRate { get; set; }

        /// <summary>Speed cap in a full dive.</summary>
        public float GlideMaxDiveSpeed { get; set; }

        public float GlideTurnRateDegreesPerSecond { get; set; }
        public float GlideStaminaPerSecond { get; set; }

        /// <summary>Minimum clearance before the glider will deploy, so it cannot be opened at ankle height.</summary>
        public float GlideDeployMinimumHeight { get; set; }

        /// <summary>How strongly a tailwind adds to (and a headwind subtracts from) glide speed.</summary>
        public float GlideWindAssist { get; set; }

        public float SwimSurfaceSpeed { get; set; }
        public float SwimDiveSpeed { get; set; }
        public float SwimStaminaPerSecond { get; set; }

        /// <summary>Submersion depth that starts a swim.</summary>
        public float SwimEntryDepth { get; set; }

        /// <summary>Shallower than this, the player wades out. Kept below the entry depth as
        /// hysteresis so standing in the surf does not flicker between states.</summary>
        public float SwimExitDepth { get; set; }

        /// <summary>Breath without the Tide Stone relic.</summary>
        public float BaseBreathSeconds { get; set; }

        public float BoatBoardingTimeoutSeconds { get; set; }
    }
}
