using System.Collections.Generic;

namespace Islebound.Core.Data
{
    /// <summary>What a buff modifies. Kept small and explicit rather than a string-keyed bag
    /// so the vitals and locomotion code can query it without allocating.</summary>
    public enum BuffEffect
    {
        None = 0,
        /// <summary>Scales stamina consumption (0.8 = 20% cheaper sprints and climbs).</summary>
        StaminaCostMultiplier,
        /// <summary>Scales stamina regeneration.</summary>
        StaminaRegenMultiplier,
        /// <summary>Scales hunger decay (a well-cooked meal slows it).</summary>
        HungerDecayMultiplier,
        /// <summary>Flat health per second, positive for regeneration and negative for poison.</summary>
        HealthPerSecond,
        /// <summary>Scales ground movement speed.</summary>
        MoveSpeedMultiplier,
        /// <summary>Fraction of environmental hazard damage negated (0-1). Fire-proof tonics, cave lamps.</summary>
        HazardResistance
    }

    /// <summary>A timed modifier. Maps to an entry of <c>PlayerState.activeBuffs</c>.</summary>
    public sealed class Buff
    {
        public string BuffId;
        public BuffEffect Effect;
        public float Magnitude;
        /// <summary>Seconds left. Negative means "until removed" (e.g. an equipped relic passive).</summary>
        public float RemainingSeconds;

        public Buff() : this(string.Empty, BuffEffect.None, 0f, 0f) { }

        public Buff(string buffId, BuffEffect effect, float magnitude, float remainingSeconds)
        {
            BuffId = buffId;
            Effect = effect;
            Magnitude = magnitude;
            RemainingSeconds = remainingSeconds;
        }

        public bool IsPermanent { get { return RemainingSeconds < 0f; } }

        public bool IsExpired { get { return !IsPermanent && RemainingSeconds <= 0f; } }

        public Buff Clone() { return new Buff(BuffId, Effect, Magnitude, RemainingSeconds); }
    }

    /// <summary>Aggregates the active buff list into the handful of numbers systems actually read.</summary>
    public static class BuffMath
    {
        /// <summary>Product of every multiplier of this effect, clamped to a sane floor.</summary>
        public static float Multiplier(IReadOnlyList<Buff> buffs, BuffEffect effect)
        {
            float result = 1f;
            if (buffs == null)
            {
                return result;
            }

            for (int i = 0; i < buffs.Count; i++)
            {
                if (buffs[i] != null && buffs[i].Effect == effect)
                {
                    result *= buffs[i].Magnitude;
                }
            }

            return result < 0f ? 0f : result;
        }

        /// <summary>Sum of every additive magnitude of this effect.</summary>
        public static float Sum(IReadOnlyList<Buff> buffs, BuffEffect effect)
        {
            float result = 0f;
            if (buffs == null)
            {
                return result;
            }

            for (int i = 0; i < buffs.Count; i++)
            {
                if (buffs[i] != null && buffs[i].Effect == effect)
                {
                    result += buffs[i].Magnitude;
                }
            }

            return result;
        }
    }
}
