namespace Islebound.Core.Survival
{
    /// <summary>
    /// Tuning for the survival loop. Every rate is per real second so it can be authored in a
    /// ScriptableObject and hot-reloaded without touching code.
    /// </summary>
    public sealed class VitalsConfig
    {
        public VitalsConfig()
        {
            // ~21 real minutes from full to empty while walking — a little under one full
            // day/night cycle, so a player who never cooks feels it by the second morning.
            HungerDecayPerSecond = 0.08f;
            StarvationHealthLossPerSecond = 0.9f;

            StaminaRegenPerSecond = 18f;
            IdleStaminaRegenBonus = 12f;
            StaminaRegenDelaySeconds = 0.6f;
            ExhaustionRecoveryThreshold = 20f;

            WellFedHungerThreshold = 70f;
            WellFedHealthRegenPerSecond = 0.6f;

            DrowningHealthLossPerSecond = 6f;
        }

        /// <summary>Base hunger drain, scaled by activity and biome.</summary>
        public float HungerDecayPerSecond { get; set; }

        /// <summary>Health lost per second once hunger hits zero.</summary>
        public float StarvationHealthLossPerSecond { get; set; }

        /// <summary>Stamina recovered per second while not spending any.</summary>
        public float StaminaRegenPerSecond { get; set; }

        /// <summary>Extra regeneration while completely still ("regenerates rapidly when idle").</summary>
        public float IdleStaminaRegenBonus { get; set; }

        /// <summary>Grace period after spending stamina before regeneration resumes.</summary>
        public float StaminaRegenDelaySeconds { get; set; }

        /// <summary>
        /// Stamina must climb back to this before sprinting, climbing, or gliding is allowed again.
        /// Without it, players bounce off zero and stutter between states every frame.
        /// </summary>
        public float ExhaustionRecoveryThreshold { get; set; }

        /// <summary>Hunger at or above this slowly heals the player.</summary>
        public float WellFedHungerThreshold { get; set; }

        public float WellFedHealthRegenPerSecond { get; set; }

        /// <summary>Health lost per second while submerged with no breath left.</summary>
        public float DrowningHealthLossPerSecond { get; set; }
    }
}
