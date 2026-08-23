using Islebound.Core.Maths;
using Islebound.Core.World;

namespace Islebound.Tests
{
    public static class WorldTests
    {
        public static void Run(TestRunner runner)
        {
            runner.Suite("World — clock, weather, wind");

            runner.Test("a full cycle takes exactly 24 real minutes", () =>
            {
                DayNightCycle clock = new DayNightCycle(6f);
                Assert.Near(24f * 60f, clock.FullCycleSeconds, 0.001f, "cycle length");

                // Step in small slices, as a running game would.
                for (int i = 0; i < 24 * 60 * 10; i++)
                {
                    clock.Tick(0.1f);
                }

                Assert.Near(6f, clock.TimeOfDay, 0.01f, "back at dawn after one full cycle");
            });

            runner.Test("day lasts 16 minutes and night 8", () =>
            {
                DayNightCycle clock = new DayNightCycle(6f);

                float elapsed = 0f;
                while (!clock.IsNight && elapsed < 30f * 60f)
                {
                    clock.Tick(0.1f);
                    elapsed += 0.1f;
                }

                Assert.Near(16f * 60f, elapsed, 0.5f, "daylight duration");

                float nightElapsed = 0f;
                while (clock.IsNight && nightElapsed < 30f * 60f)
                {
                    clock.Tick(0.1f);
                    nightElapsed += 0.1f;
                }

                Assert.Near(8f * 60f, nightElapsed, 0.5f, "night duration");
            });

            runner.Test("a single large delta produces the same time as many small ones", () =>
            {
                DayNightCycle stepped = new DayNightCycle(8f);
                DayNightCycle jumped = new DayNightCycle(8f);

                for (int i = 0; i < 6000; i++)
                {
                    stepped.Tick(0.1f);
                }

                jumped.Tick(600f);

                Assert.Near(stepped.TimeOfDay, jumped.TimeOfDay, 0.02f, "time of day matches");
                Assert.Equal(stepped.DayNumber, jumped.DayNumber, "day number matches");
            });

            runner.Test("dawn increments the day number and raises the event", () =>
            {
                DayNightCycle clock = new DayNightCycle(20f);
                int raised = 0;
                clock.DayBroke += day => raised++;

                clock.Tick(8f * 60f + 1f);

                Assert.Equal(1, raised, "DayBroke fired once");
                Assert.Equal(2, clock.DayNumber, "day advanced");
                Assert.False(clock.IsNight, "it is daytime after dawn");
            });

            runner.Test("weather is deterministic for a given seed", () =>
            {
                string first = RunWeather(1234u);
                string second = RunWeather(1234u);
                string different = RunWeather(9999u);

                Assert.Equal(first, second, "same seed replays the same forecast");
                Assert.True(first != different, "a different seed diverges");
            });

            runner.Test("volcanic ash needs volcanic activity nearby", () =>
            {
                WeatherSystem weather = new WeatherSystem(new DeterministicRandom(7u));
                weather.VolcanicActivity = 0f;

                for (int i = 0; i < 400; i++)
                {
                    weather.Advance();
                    Assert.True(
                        weather.Current != WeatherState.VolcanicAsh,
                        "no ashfall away from a volcano");
                }
            });

            runner.Test("rain speeds crops and quenches flame; ash smothers them", () =>
            {
                Assert.Greater(
                    WeatherTable.Get(WeatherState.Rain).CropGrowthMultiplier, 1f, "rain grows crops");
                Assert.True(
                    WeatherTable.Get(WeatherState.Rain).ExtinguishesOpenFlame, "rain puts out fires");
                Assert.Less(
                    WeatherTable.Get(WeatherState.VolcanicAsh).CropGrowthMultiplier, 1f, "ash kills crops");
                Assert.Greater(
                    WeatherTable.Get(WeatherState.Storm).WaveHeight,
                    WeatherTable.Get(WeatherState.Clear).WaveHeight,
                    "storms raise the swell");
            });

            runner.Test("wind alignment reads +1 downwind and -1 upwind", () =>
            {
                WindField wind = new WindField(
                    new DeterministicRandom(3u), new Vec3(0f, 0f, 1f), 10f);

                Assert.Near(1f, wind.AlignmentWith(new Vec3(0f, 0f, 1f)), 0.001f, "running downwind");
                Assert.Near(-1f, wind.AlignmentWith(new Vec3(0f, 0f, -1f)), 0.001f, "beating upwind");
                Assert.Near(0f, wind.AlignmentWith(new Vec3(1f, 0f, 0f)), 0.001f, "on a beam reach");
            });

            runner.Test("a storm strengthens the wind", () =>
            {
                IslandWorld world = new IslandWorld(42u);
                world.Weather.Force(WeatherState.Clear, 600f);
                world.Tick(0.1f);
                float calm = world.WindSpeed;

                world.Weather.Force(WeatherState.Storm, 600f);
                world.Tick(0.1f);

                Assert.Greater(world.WindSpeed, calm, "storm wind exceeds calm wind");
            });
        }

        private static string RunWeather(uint seed)
        {
            WeatherSystem weather = new WeatherSystem(new DeterministicRandom(seed));
            weather.VolcanicActivity = 1f;

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < 24; i++)
            {
                weather.Advance();
                builder.Append(weather.Current).Append(',');
            }

            return builder.ToString();
        }
    }
}
