using System;
using System.Collections.Generic;
using Islebound.Core.Maths;

namespace Islebound.Core.World
{
    /// <summary>Weather states from the GDD's dynamic weather system.</summary>
    public enum WeatherState
    {
        Clear = 0,
        Rain,
        Storm,
        Fog,
        VolcanicAsh
    }

    /// <summary>Gameplay consequences of a weather state, read by farming, vitals, and sailing.</summary>
    public sealed class WeatherProfile
    {
        public WeatherProfile(
            WeatherState state,
            float cropGrowthMultiplier,
            bool extinguishesOpenFlame,
            float visibilityRange,
            float staminaDrainPerSecond,
            float windSpeedMultiplier,
            float waveHeight)
        {
            State = state;
            CropGrowthMultiplier = cropGrowthMultiplier;
            ExtinguishesOpenFlame = extinguishesOpenFlame;
            VisibilityRange = visibilityRange;
            StaminaDrainPerSecond = staminaDrainPerSecond;
            WindSpeedMultiplier = windSpeedMultiplier;
            WaveHeight = waveHeight;
        }

        public WeatherState State { get; private set; }

        /// <summary>Rain speeds crops up; ash smothers them.</summary>
        public float CropGrowthMultiplier { get; private set; }

        /// <summary>Rain and storms quench campfires and forges left uncovered.</summary>
        public bool ExtinguishesOpenFlame { get; private set; }

        /// <summary>Metres of clear sight, driving fog density and the culling distance.</summary>
        public float VisibilityRange { get; private set; }

        /// <summary>Ambient stamina cost per second (volcanic ash makes every action laboured).</summary>
        public float StaminaDrainPerSecond { get; private set; }

        /// <summary>Scales the base wind speed, which in turn drives sailing and gliding.</summary>
        public float WindSpeedMultiplier { get; private set; }

        /// <summary>Metres of swell. Storms make open-ocean navigation genuinely dangerous.</summary>
        public float WaveHeight { get; private set; }
    }

    /// <summary>Weather profile lookup.</summary>
    public static class WeatherTable
    {
        private static readonly Dictionary<WeatherState, WeatherProfile> Profiles =
            new Dictionary<WeatherState, WeatherProfile>
            {
                { WeatherState.Clear,       new WeatherProfile(WeatherState.Clear,       1.00f, false, 1200f, 0.0f, 1.0f, 0.3f) },
                { WeatherState.Rain,        new WeatherProfile(WeatherState.Rain,        1.75f, true,   450f, 0.0f, 1.3f, 1.2f) },
                { WeatherState.Storm,       new WeatherProfile(WeatherState.Storm,       1.40f, true,   220f, 0.5f, 2.4f, 4.5f) },
                { WeatherState.Fog,         new WeatherProfile(WeatherState.Fog,         1.00f, false,  90f,  0.0f, 0.5f, 0.4f) },
                { WeatherState.VolcanicAsh, new WeatherProfile(WeatherState.VolcanicAsh, 0.40f, false, 160f,  1.2f, 0.8f, 0.6f) }
            };

        public static WeatherProfile Get(WeatherState state)
        {
            WeatherProfile profile;
            return Profiles.TryGetValue(state, out profile) ? profile : Profiles[WeatherState.Clear];
        }
    }

    /// <summary>
    /// Markov-style weather driver. Each state runs for a randomised duration then rolls a
    /// weighted transition, so weather trends believably (rain often precedes a storm, storms
    /// blow out to clear) instead of flickering. All rolls come from the world's
    /// <see cref="DeterministicRandom"/>, so a reloaded save reproduces the same forecast.
    /// </summary>
    public sealed class WeatherSystem
    {
        private static readonly WeatherState[] AllStates =
        {
            WeatherState.Clear, WeatherState.Rain, WeatherState.Storm,
            WeatherState.Fog, WeatherState.VolcanicAsh
        };

        // Rows are the current state, columns follow AllStates order.
        private static readonly float[][] TransitionWeights =
        {
            //                 Clear  Rain  Storm  Fog   Ash
            /* Clear */ new[] { 0.00f, 0.45f, 0.05f, 0.35f, 0.15f },
            /* Rain  */ new[] { 0.40f, 0.00f, 0.40f, 0.15f, 0.05f },
            /* Storm */ new[] { 0.35f, 0.50f, 0.00f, 0.10f, 0.05f },
            /* Fog   */ new[] { 0.60f, 0.25f, 0.05f, 0.00f, 0.10f },
            /* Ash   */ new[] { 0.70f, 0.20f, 0.05f, 0.05f, 0.00f }
        };

        private readonly DeterministicRandom random;
        private float secondsRemaining;

        public WeatherSystem(DeterministicRandom random) : this(random, WeatherState.Clear) { }

        public WeatherSystem(DeterministicRandom random, WeatherState initialState)
        {
            if (random == null)
            {
                throw new ArgumentNullException("random");
            }

            this.random = random;
            MinStateSeconds = 90f;
            MaxStateSeconds = 420f;
            Current = initialState;
            secondsRemaining = RollDuration();
        }

        /// <summary>Raised when the weather changes, so VFX/audio can cross-fade.</summary>
        public event Action<WeatherState, WeatherState> WeatherChanged;

        public WeatherState Current { get; private set; }

        public WeatherProfile Profile { get { return WeatherTable.Get(Current); } }

        public float SecondsRemaining { get { return secondsRemaining; } }

        public float MinStateSeconds { get; set; }

        public float MaxStateSeconds { get; set; }

        /// <summary>
        /// Biases transitions toward volcanic ash while the player is near an active volcano.
        /// Set by the streaming layer as islands load. 0 disables ash entirely.
        /// </summary>
        public float VolcanicActivity { get; set; }

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            secondsRemaining -= deltaSeconds;
            if (secondsRemaining > 0f)
            {
                return;
            }

            Advance();
        }

        /// <summary>Immediately rolls the next weather state (also used by the "sleep until morning" flow).</summary>
        public void Advance()
        {
            WeatherState previous = Current;
            Current = RollNext(previous);
            secondsRemaining = RollDuration();

            if (Current != previous && WeatherChanged != null)
            {
                WeatherChanged(previous, Current);
            }
        }

        /// <summary>Forces a state, e.g. for a scripted story beat or the save system.</summary>
        public void Force(WeatherState state, float durationSeconds)
        {
            WeatherState previous = Current;
            Current = state;
            secondsRemaining = durationSeconds > 0f ? durationSeconds : RollDuration();

            if (Current != previous && WeatherChanged != null)
            {
                WeatherChanged(previous, Current);
            }
        }

        private float RollDuration() { return random.Range(MinStateSeconds, MaxStateSeconds); }

        private WeatherState RollNext(WeatherState from)
        {
            int row = IndexOf(from);
            float[] weights = TransitionWeights[row];

            float total = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                total += WeightFor(i, weights[i]);
            }

            if (total <= 0f)
            {
                return WeatherState.Clear;
            }

            float roll = random.NextFloat() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= WeightFor(i, weights[i]);
                if (roll <= 0f)
                {
                    return AllStates[i];
                }
            }

            return WeatherState.Clear;
        }

        private float WeightFor(int stateIndex, float baseWeight)
        {
            if (AllStates[stateIndex] != WeatherState.VolcanicAsh)
            {
                return baseWeight;
            }

            // Ash only occurs near active volcanism, scaled by how active the region is.
            return baseWeight * MathUtil.Clamp(VolcanicActivity, 0f, 3f);
        }

        private static int IndexOf(WeatherState state)
        {
            for (int i = 0; i < AllStates.Length; i++)
            {
                if (AllStates[i] == state)
                {
                    return i;
                }
            }

            return 0;
        }
    }
}
