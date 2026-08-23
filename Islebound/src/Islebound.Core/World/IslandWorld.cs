using Islebound.Core.Factions;
using Islebound.Core.Maths;

namespace Islebound.Core.World
{
    /// <summary>
    /// Global world state: the clock, the weather driver, the wind field, and faction standings.
    /// Mirrors the <c>IslandWorld</c> block of the data spec (timeOfDay, currentWeather,
    /// windDirection, windSpeed, activeFactions) and is the single object the save system
    /// serialises for world-level data.
    /// </summary>
    public sealed class IslandWorld
    {
        public IslandWorld() : this(0x5EED1E) { }

        public IslandWorld(uint seed)
        {
            Seed = seed;
            Random = new DeterministicRandom(seed);
            Clock = new DayNightCycle(8f);
            Weather = new WeatherSystem(Random);
            Wind = new WindField(Random);
            Factions = new FactionRegistry();
        }

        /// <summary>World-generation seed; kept so terrain regenerates identically on load.</summary>
        public uint Seed { get; private set; }

        /// <summary>Shared RNG for every non-deterministic world roll.</summary>
        public DeterministicRandom Random { get; private set; }

        public DayNightCycle Clock { get; private set; }

        public WeatherSystem Weather { get; private set; }

        public WindField Wind { get; private set; }

        public FactionRegistry Factions { get; private set; }

        /// <summary>Convenience mirror of <c>IslandWorld.timeOfDay</c>.</summary>
        public float TimeOfDay { get { return Clock.TimeOfDay; } }

        /// <summary>Convenience mirror of <c>IslandWorld.currentWeather</c>.</summary>
        public WeatherState CurrentWeather { get { return Weather.Current; } }

        /// <summary>Convenience mirror of <c>IslandWorld.windDirection</c>.</summary>
        public Vec3 WindDirection { get { return Wind.Direction; } }

        /// <summary>Convenience mirror of <c>IslandWorld.windSpeed</c>.</summary>
        public float WindSpeed { get { return Wind.Speed; } }

        /// <summary>Growth rate multiplier for planted crops, from the active weather.</summary>
        public float CropGrowthMultiplier { get { return Weather.Profile.CropGrowthMultiplier; } }

        /// <summary>Swell height driving ocean displacement and boat pitch.</summary>
        public float WaveHeight { get { return Weather.Profile.WaveHeight; } }

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            Clock.Tick(deltaSeconds);
            Weather.Tick(deltaSeconds);

            // Wind reads the weather each frame, so a storm rolling in strengthens it immediately.
            Wind.WeatherMultiplier = Weather.Profile.WindSpeedMultiplier;
            Wind.Tick(deltaSeconds);
        }

        /// <summary>Reseeds the world; used only by the save system when loading.</summary>
        public void RestoreSeed(uint seed, uint randomState)
        {
            Seed = seed;
            Random.State = randomState;
        }
    }
}
