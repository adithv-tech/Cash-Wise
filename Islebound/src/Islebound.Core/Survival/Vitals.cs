using System;
using Islebound.Core.Data;
using Islebound.Core.Maths;
using Islebound.Core.World;

namespace Islebound.Core.Survival
{
    /// <summary>Per-frame environmental and activity inputs to the survival tick.</summary>
    public struct VitalsTickInput
    {
        /// <summary>Biome the player currently occupies.</summary>
        public Biome Biome;

        /// <summary>Active weather, for ambient drain (volcanic ash) and effects.</summary>
        public WeatherState Weather;

        /// <summary>
        /// Activity cost of what the player is doing, from the locomotion state
        /// ("rate scales with action complexity"). 1 = walking, 0.5 = standing, 2.2 = climbing.
        /// </summary>
        public float ActivityHungerMultiplier;

        /// <summary>Stamina the current locomotion state wants to spend this frame, before modifiers.</summary>
        public float StaminaSpendThisFrame;

        /// <summary>True when the player is completely still, enabling the fast idle regeneration.</summary>
        public bool IsIdle;

        /// <summary>True when carrying a lit torch or lantern, mitigating cavern hazards.</summary>
        public bool HasLightSource;

        /// <summary>True when underwater with the breath meter empty.</summary>
        public bool IsDrowning;

        public static VitalsTickInput Default
        {
            get
            {
                VitalsTickInput input = new VitalsTickInput();
                input.Biome = Biome.CoastalBeach;
                input.Weather = WeatherState.Clear;
                input.ActivityHungerMultiplier = 1f;
                input.StaminaSpendThisFrame = 0f;
                input.IsIdle = false;
                input.HasLightSource = false;
                input.IsDrowning = false;
                return input;
            }
        }
    }

    /// <summary>Why the player lost health, so the damage feedback and death screen can explain it.</summary>
    public enum DamageSource
    {
        Unknown = 0,
        Starvation,
        EnvironmentalHazard,
        Drowning,
        Combat,
        Fall
    }

    /// <summary>
    /// The survival state machine: health, hunger, and stamina, plus the exhaustion latch the
    /// locomotion states gate on. Owns all writes to those three vitals so damage, decay, and
    /// regeneration cannot fight each other across systems.
    /// </summary>
    public sealed class Vitals
    {
        private readonly PlayerState player;
        private readonly VitalsConfig config;
        private float regenDelayTimer;
        private bool takingHarmThisFrame;

        public Vitals(PlayerState player) : this(player, new VitalsConfig()) { }

        public Vitals(PlayerState player, VitalsConfig config)
        {
            if (player == null)
            {
                throw new ArgumentNullException("player");
            }

            this.player = player;
            this.config = config ?? new VitalsConfig();
        }

        /// <summary>Raised whenever health drops, carrying the amount and the cause.</summary>
        public event Action<float, DamageSource> Damaged;

        /// <summary>Raised once when health reaches zero.</summary>
        public event Action Died;

        /// <summary>Raised when stamina bottoms out and again when it recovers.</summary>
        public event Action<bool> ExhaustionChanged;

        public VitalsConfig Config { get { return config; } }

        public float Health { get { return player.Health; } }

        public float Hunger { get { return player.Hunger; } }

        public float Stamina { get { return player.Stamina; } }

        /// <summary>
        /// True from the moment stamina hits zero until it climbs back past
        /// <see cref="VitalsConfig.ExhaustionRecoveryThreshold"/>. Sprinting, climbing, and
        /// gliding all refuse to start while set.
        /// </summary>
        public bool IsExhausted { get; private set; }

        public bool IsStarving { get { return player.Hunger <= 0f; } }

        public void Tick(float deltaSeconds, VitalsTickInput input)
        {
            if (deltaSeconds <= 0f || !player.IsAlive)
            {
                return;
            }

            player.TickBuffs(deltaSeconds);
            takingHarmThisFrame = false;

            BiomeProfile biome = BiomeTable.Get(input.Biome);
            WeatherProfile weather = WeatherTable.Get(input.Weather);

            TickHunger(deltaSeconds, input, biome);
            TickStamina(deltaSeconds, input, biome, weather);
            TickHazards(deltaSeconds, input, biome);
            TickPassiveHealth(deltaSeconds);
        }

        /// <summary>
        /// Spends stamina for an action (a swing, a jump, a frame of climbing).
        /// Returns false and spends nothing when the player cannot afford it, so callers can
        /// refuse the action rather than letting it happen for free.
        /// </summary>
        public bool TrySpendStamina(float amount)
        {
            if (amount <= 0f)
            {
                return true;
            }

            float cost = amount * BuffMath.Multiplier(player.ActiveBuffs, BuffEffect.StaminaCostMultiplier);
            if (player.Stamina < cost)
            {
                return false;
            }

            ApplyStaminaSpend(cost);
            return true;
        }

        /// <summary>
        /// Spends what it can and reports whether the full amount was covered. Continuous drains
        /// (climbing, gliding) use this: running dry mid-action drops the player rather than
        /// freezing them.
        /// </summary>
        public bool SpendStaminaPartial(float amount)
        {
            if (amount <= 0f)
            {
                return true;
            }

            float cost = amount * BuffMath.Multiplier(player.ActiveBuffs, BuffEffect.StaminaCostMultiplier);
            bool covered = player.Stamina >= cost;
            ApplyStaminaSpend(cost);
            return covered;
        }

        public void RestoreStamina(float amount)
        {
            if (amount <= 0f)
            {
                return;
            }

            SetStamina(player.Stamina + amount);
        }

        public void Eat(float hungerRestored, float healthRestored)
        {
            player.Hunger = MathUtil.Clamp(player.Hunger + hungerRestored, 0f, PlayerState.MaxVital);
            if (healthRestored > 0f)
            {
                Heal(healthRestored);
            }
        }

        public void Heal(float amount)
        {
            if (amount <= 0f || !player.IsAlive)
            {
                return;
            }

            player.Health = MathUtil.Clamp(player.Health + amount, 0f, PlayerState.MaxVital);
        }

        public void ApplyDamage(float amount, DamageSource source)
        {
            if (amount <= 0f || !player.IsAlive)
            {
                return;
            }

            // Hazard resistance covers the environment only; it should not blunt a spear thrust.
            if (source == DamageSource.EnvironmentalHazard)
            {
                float resistance = MathUtil.Clamp01(BuffMath.Sum(player.ActiveBuffs, BuffEffect.HazardResistance));
                amount *= 1f - resistance;
                if (amount <= 0f)
                {
                    return;
                }
            }

            player.Health = MathUtil.Clamp(player.Health - amount, 0f, PlayerState.MaxVital);

            if (Damaged != null)
            {
                Damaged(amount, source);
            }

            if (player.Health <= 0f && Died != null)
            {
                Died();
            }
        }

        /// <summary>Respawn / bed-rest reset.</summary>
        public void Revive(float health, float hunger, float stamina)
        {
            player.Health = MathUtil.Clamp(health, 0f, PlayerState.MaxVital);
            player.Hunger = MathUtil.Clamp(hunger, 0f, PlayerState.MaxVital);
            SetStamina(stamina);
            regenDelayTimer = 0f;
        }

        private void TickHunger(float deltaSeconds, VitalsTickInput input, BiomeProfile biome)
        {
            float activity = input.ActivityHungerMultiplier <= 0f ? 1f : input.ActivityHungerMultiplier;
            float decay = config.HungerDecayPerSecond
                * activity
                * biome.HungerDecayMultiplier
                * BuffMath.Multiplier(player.ActiveBuffs, BuffEffect.HungerDecayMultiplier);

            player.Hunger = MathUtil.Clamp(player.Hunger - (decay * deltaSeconds), 0f, PlayerState.MaxVital);

            if (IsStarving)
            {
                takingHarmThisFrame = true;
                ApplyDamage(config.StarvationHealthLossPerSecond * deltaSeconds, DamageSource.Starvation);
            }
        }

        private void TickStamina(
            float deltaSeconds, VitalsTickInput input, BiomeProfile biome, WeatherProfile weather)
        {
            float spend = input.StaminaSpendThisFrame * biome.StaminaDrainMultiplier;
            spend += weather.StaminaDrainPerSecond * deltaSeconds;

            if (spend > 0f)
            {
                SpendStaminaPartial(spend);
                return;
            }

            // Nothing was spent this frame: count down the grace period, then regenerate.
            regenDelayTimer -= deltaSeconds;
            if (regenDelayTimer > 0f)
            {
                return;
            }

            float regen = config.StaminaRegenPerSecond;
            if (input.IsIdle)
            {
                regen += config.IdleStaminaRegenBonus;
            }

            regen *= biome.StaminaRegenMultiplier;
            regen *= BuffMath.Multiplier(player.ActiveBuffs, BuffEffect.StaminaRegenMultiplier);

            SetStamina(player.Stamina + (regen * deltaSeconds));
        }

        private void TickHazards(float deltaSeconds, VitalsTickInput input, BiomeProfile biome)
        {
            if (input.IsDrowning)
            {
                takingHarmThisFrame = true;
                ApplyDamage(config.DrowningHealthLossPerSecond * deltaSeconds, DamageSource.Drowning);
            }

            if (biome.UnprotectedHealthDrainPerSecond <= 0f)
            {
                return;
            }

            // A cavern is only hazardous in the dark; volcanic heat burns regardless of torches.
            if (biome.RequiresLight && input.HasLightSource)
            {
                return;
            }

            takingHarmThisFrame = true;
            ApplyDamage(
                biome.UnprotectedHealthDrainPerSecond * deltaSeconds, DamageSource.EnvironmentalHazard);
        }

        private void TickPassiveHealth(float deltaSeconds)
        {
            float buffRegen = BuffMath.Sum(player.ActiveBuffs, BuffEffect.HealthPerSecond);
            if (buffRegen < 0f)
            {
                ApplyDamage(-buffRegen * deltaSeconds, DamageSource.EnvironmentalHazard);
            }
            else if (buffRegen > 0f)
            {
                Heal(buffRegen * deltaSeconds);
            }

            // Being well fed does not out-heal a hazard: without this, the passive 0.6/s
            // regeneration cancels the cavern's 0.45/s drain outright and a dark cave becomes
            // harmless to anyone who has eaten recently.
            if (player.Hunger >= config.WellFedHungerThreshold && !takingHarmThisFrame)
            {
                Heal(config.WellFedHealthRegenPerSecond * deltaSeconds);
            }
        }

        private void ApplyStaminaSpend(float cost)
        {
            regenDelayTimer = config.StaminaRegenDelaySeconds;
            SetStamina(player.Stamina - cost);
        }

        private void SetStamina(float value)
        {
            player.Stamina = MathUtil.Clamp(value, 0f, PlayerState.MaxVital);
            UpdateExhaustion();
        }

        private void UpdateExhaustion()
        {
            bool wasExhausted = IsExhausted;

            if (!IsExhausted && player.Stamina <= 0f)
            {
                IsExhausted = true;
            }
            else if (IsExhausted && player.Stamina >= config.ExhaustionRecoveryThreshold)
            {
                IsExhausted = false;
            }

            if (IsExhausted != wasExhausted && ExhaustionChanged != null)
            {
                ExhaustionChanged(IsExhausted);
            }
        }
    }
}
