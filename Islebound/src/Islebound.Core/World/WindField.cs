using System;
using Islebound.Core.Maths;

namespace Islebound.Core.World
{
    /// <summary>
    /// Global wind, the shared input to sailing, gliding, foliage, and VFX.
    /// Direction drifts slowly and continuously so a sail trimmed now stays roughly trimmed a
    /// minute from now; speed is the weather-scaled base plus a gust term. Matches
    /// <c>IslandWorld.windDirection</c> / <c>windSpeed</c> in the data spec.
    /// </summary>
    public sealed class WindField
    {
        private readonly DeterministicRandom random;
        private Vec3 direction;
        private Vec3 targetDirection;
        private float retargetTimer;
        private float gust;
        private float gustTarget;

        public WindField(DeterministicRandom random)
            : this(random, new Vec3(0.707f, 0f, 0.707f), 12.5f)
        {
        }

        public WindField(DeterministicRandom random, Vec3 initialDirection, float baseSpeed)
        {
            if (random == null)
            {
                throw new ArgumentNullException("random");
            }

            this.random = random;
            direction = Flatten(initialDirection);
            targetDirection = direction;
            BaseSpeed = baseSpeed;
            WeatherMultiplier = 1f;
            TurnRateDegreesPerSecond = 3f;
            RetargetIntervalSeconds = 25f;
            MaxGust = 6f;
            retargetTimer = RetargetIntervalSeconds;
        }

        /// <summary>Unit vector in the XZ plane the wind blows *toward*.</summary>
        public Vec3 Direction { get { return direction; } }

        /// <summary>Current speed in m/s, including weather scaling and the live gust.</summary>
        public float Speed
        {
            get { return MathUtil.Max(0f, (BaseSpeed * WeatherMultiplier) + gust); }
        }

        /// <summary>Calm-weather speed before scaling.</summary>
        public float BaseSpeed { get; set; }

        /// <summary>Driven from <see cref="WeatherProfile.WindSpeedMultiplier"/> each frame.</summary>
        public float WeatherMultiplier { get; set; }

        public float TurnRateDegreesPerSecond { get; set; }

        public float RetargetIntervalSeconds { get; set; }

        public float MaxGust { get; set; }

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            retargetTimer -= deltaSeconds;
            if (retargetTimer <= 0f)
            {
                retargetTimer = RetargetIntervalSeconds;
                targetDirection = RandomFlatDirection();
                gustTarget = random.Range(-MaxGust * 0.5f, MaxGust);
            }

            // Rotate toward the new heading at a bounded angular rate.
            float maxStep = (float)System.Math.Sin(TurnRateDegreesPerSecond * MathUtil.Deg2Rad * deltaSeconds);
            direction = Flatten(Vec3.MoveTowards(direction, targetDirection, maxStep));
            gust = MathUtil.MoveTowards(gust, gustTarget, deltaSeconds * 1.5f);
        }

        /// <summary>
        /// How well a heading is aligned with the wind: 1 running straight downwind,
        /// 0 across it, -1 beating directly into it. The sailing state uses this to derive
        /// acceleration, top speed, and turning radius.
        /// </summary>
        public float AlignmentWith(Vec3 heading)
        {
            Vec3 flat = Flatten(heading);
            if (flat.SqrMagnitude <= MathUtil.Epsilon)
            {
                return 0f;
            }

            return MathUtil.Clamp(Vec3.Dot(direction, flat), -1f, 1f);
        }

        /// <summary>Restores wind from a save file.</summary>
        public void Restore(Vec3 savedDirection, float savedSpeed)
        {
            direction = Flatten(savedDirection);
            targetDirection = direction;
            gust = 0f;
            gustTarget = 0f;

            float multiplier = WeatherMultiplier <= 0f ? 1f : WeatherMultiplier;
            BaseSpeed = MathUtil.Max(0f, savedSpeed / multiplier);
        }

        private Vec3 RandomFlatDirection()
        {
            float angle = random.Range(0f, 360f) * MathUtil.Deg2Rad;
            return new Vec3((float)System.Math.Sin(angle), 0f, (float)System.Math.Cos(angle));
        }

        private static Vec3 Flatten(Vec3 v)
        {
            Vec3 flat = v.Flat;
            return flat.SqrMagnitude <= MathUtil.Epsilon ? new Vec3(0f, 0f, 1f) : flat.Normalized;
        }
    }
}
