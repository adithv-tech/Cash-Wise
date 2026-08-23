using Islebound.Core.Maths;
using Islebound.Core.World;

namespace Islebound.Core.Locomotion
{
    /// <summary>Hull tuning. A raft and a sloop differ only in these numbers.</summary>
    public sealed class BoatConfig
    {
        public BoatConfig()
        {
            HullSpeed = 3.5f;
            WindEfficiency = 0.55f;
            BaseAcceleration = 2.4f;
            DragPerSecond = 0.6f;
            MaxTurnRateDegreesPerSecond = 55f;

            // A hull turns lazily at speed: at top speed only 30% of the standing turn rate is
            // available, which is what gives the boat a believable turning radius rather than
            // letting it pivot on the spot.
            TurnRateAtTopSpeed = 0.3f;
            WaveDragPerMetre = 0.08f;
        }

        /// <summary>Speed under oars alone, with no wind at all.</summary>
        public float HullSpeed { get; set; }

        /// <summary>Fraction of wind speed convertible to boat speed on a perfect run.</summary>
        public float WindEfficiency { get; set; }

        public float BaseAcceleration { get; set; }

        /// <summary>Passive deceleration when the sail is not drawing.</summary>
        public float DragPerSecond { get; set; }

        public float MaxTurnRateDegreesPerSecond { get; set; }

        /// <summary>Share of the turn rate still available at top speed (0-1).</summary>
        public float TurnRateAtTopSpeed { get; set; }

        /// <summary>Speed lost per metre of swell; storms make headway genuinely hard.</summary>
        public float WaveDragPerMetre { get; set; }
    }

    /// <summary>
    /// A sailable vessel. Kept as plain data plus one integration step so the same class serves the
    /// player's boat, a derelict drifting on the current, and an NPC trader's hull.
    /// </summary>
    public sealed class Boat
    {
        public Boat(string boatId) : this(boatId, new BoatConfig()) { }

        public Boat(string boatId, BoatConfig config)
        {
            BoatId = boatId;
            Config = config ?? new BoatConfig();
            Position = Vec3.Zero;
            HeadingDegrees = 0f;
            Speed = 0f;
        }

        public string BoatId { get; private set; }

        public BoatConfig Config { get; private set; }

        public Vec3 Position { get; set; }

        /// <summary>Compass heading in degrees; 0 faces +Z.</summary>
        public float HeadingDegrees { get; set; }

        /// <summary>Current forward speed in m/s. Never negative; reversing is not modelled.</summary>
        public float Speed { get; set; }

        public Vec3 Forward
        {
            get
            {
                float yaw = HeadingDegrees * MathUtil.Deg2Rad;
                return new Vec3((float)System.Math.Sin(yaw), 0f, (float)System.Math.Cos(yaw));
            }
        }

        /// <summary>
        /// Top speed achievable on the current point of sail. Running downwind converts the most
        /// wind into headway; beating upwind falls back toward bare hull speed.
        /// </summary>
        public float TopSpeedIn(WindField wind, float waveHeight)
        {
            float alignment = wind.AlignmentWith(Forward);

            // Remap [-1, 1] alignment to a [0, 1] efficiency curve.
            float pointOfSail = MathUtil.Clamp01((alignment + 1f) * 0.5f);
            float fromWind = wind.Speed * Config.WindEfficiency * pointOfSail;
            float top = Config.HullSpeed + fromWind;

            return MathUtil.Max(0.5f, top - (waveHeight * Config.WaveDragPerMetre * top));
        }

        /// <summary>Acceleration available right now; a luffing sail accelerates poorly.</summary>
        public float AccelerationIn(WindField wind)
        {
            float alignment = wind.AlignmentWith(Forward);
            float pointOfSail = MathUtil.Clamp01((alignment + 1f) * 0.5f);
            return Config.BaseAcceleration * MathUtil.Lerp(0.35f, 1f, pointOfSail);
        }

        /// <summary>Degrees per second the rudder can turn the hull at the current speed.</summary>
        public float TurnRateAt(float topSpeed)
        {
            float speedFraction = topSpeed <= 0f ? 0f : MathUtil.Clamp01(Speed / topSpeed);
            float scale = MathUtil.Lerp(1f, Config.TurnRateAtTopSpeed, speedFraction);
            return Config.MaxTurnRateDegreesPerSecond * scale;
        }

        /// <summary>
        /// Integrates one frame of sailing.
        /// <paramref name="throttle"/> is sail trim in [-1, 1] and <paramref name="rudder"/> is
        /// steering in [-1, 1].
        /// </summary>
        public void Tick(float deltaSeconds, float throttle, float rudder, WindField wind, float waveHeight)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            float topSpeed = TopSpeedIn(wind, waveHeight);

            HeadingDegrees = MathUtil.Repeat(
                HeadingDegrees + (MathUtil.Clamp(rudder, -1f, 1f) * TurnRateAt(topSpeed) * deltaSeconds),
                360f);

            throttle = MathUtil.Clamp(throttle, -1f, 1f);
            if (throttle > 0f)
            {
                Speed = MathUtil.MoveTowards(
                    Speed, topSpeed * throttle, AccelerationIn(wind) * throttle * deltaSeconds);
            }
            else
            {
                // Sail furled or backed: bleed off speed rather than driving astern.
                float brake = Config.DragPerSecond * (1f + (-throttle * 2f));
                Speed = MathUtil.MoveTowards(Speed, 0f, brake * deltaSeconds);
            }

            Speed = MathUtil.Max(0f, Speed);
            Position += Forward * (Speed * deltaSeconds);
        }
    }
}
