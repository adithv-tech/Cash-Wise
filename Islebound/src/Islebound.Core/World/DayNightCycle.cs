using System;
using Islebound.Core.Maths;

namespace Islebound.Core.World
{
    /// <summary>
    /// World clock. The GDD specifies a 24-minute real-time cycle split 16 minutes of day to
    /// 8 minutes of night — which is *not* a constant hours-per-second rate, because the day
    /// arc (06:00-20:00) spans 14 in-game hours while night spans 10. This class therefore runs
    /// two rates and switches between them at dawn and dusk, so both the 24-minute total and the
    /// 16/8 split hold exactly.
    /// </summary>
    public sealed class DayNightCycle
    {
        public const float HoursPerDay = 24f;

        private float dayStartHour = 6f;
        private float nightStartHour = 20f;
        private float dayDurationSeconds = 16f * 60f;
        private float nightDurationSeconds = 8f * 60f;

        public DayNightCycle() : this(8f) { }

        public DayNightCycle(float startHour)
        {
            TimeOfDay = MathUtil.Repeat(startHour, HoursPerDay);
            DayNumber = 1;
        }

        /// <summary>Raised at 06:00 with the new day number.</summary>
        public event Action<int> DayBroke;

        /// <summary>Raised at 20:00.</summary>
        public event Action NightFell;

        /// <summary>In-game hour in [0, 24). Matches <c>IslandWorld.timeOfDay</c> in the data spec.</summary>
        public float TimeOfDay { get; private set; }

        /// <summary>Days survived, starting at 1. Drives crop stages and NPC schedules.</summary>
        public int DayNumber { get; private set; }

        public float DayStartHour
        {
            get { return dayStartHour; }
            set { dayStartHour = MathUtil.Repeat(value, HoursPerDay); }
        }

        public float NightStartHour
        {
            get { return nightStartHour; }
            set { nightStartHour = MathUtil.Repeat(value, HoursPerDay); }
        }

        public float DayDurationSeconds
        {
            get { return dayDurationSeconds; }
            set { dayDurationSeconds = MathUtil.Max(1f, value); }
        }

        public float NightDurationSeconds
        {
            get { return nightDurationSeconds; }
            set { nightDurationSeconds = MathUtil.Max(1f, value); }
        }

        /// <summary>Real seconds for one full 24-hour cycle (24 minutes by default).</summary>
        public float FullCycleSeconds { get { return DayDurationSeconds + NightDurationSeconds; } }

        public bool IsNight
        {
            get { return !IsBetween(TimeOfDay, dayStartHour, nightStartHour); }
        }

        /// <summary>
        /// 0 at dawn, 1 at dusk while it is day; used to drive the sun's arc. Night-time returns
        /// the equivalent progression for the moon.
        /// </summary>
        public float SegmentProgress
        {
            get
            {
                return IsNight
                    ? Progress(TimeOfDay, nightStartHour, dayStartHour)
                    : Progress(TimeOfDay, dayStartHour, nightStartHour);
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            // Consume the frame in segments so a long delta (or a low frame rate) still fires
            // dawn/dusk events in order and applies the correct rate on each side of a boundary.
            float remaining = deltaSeconds;
            int guard = 0;

            while (remaining > 0f && guard++ < 64)
            {
                bool night = IsNight;
                float boundary = night ? dayStartHour : nightStartHour;
                float hoursToBoundary = HoursUntil(TimeOfDay, boundary);
                float rate = HoursPerSecond(night);
                float secondsToBoundary = hoursToBoundary / rate;

                if (secondsToBoundary > remaining)
                {
                    TimeOfDay = MathUtil.Repeat(TimeOfDay + (remaining * rate), HoursPerDay);
                    return;
                }

                // Land exactly on the boundary, fire the event, and continue with the new rate.
                remaining -= secondsToBoundary;
                TimeOfDay = boundary;

                if (night)
                {
                    DayNumber++;
                    if (DayBroke != null) { DayBroke(DayNumber); }
                }
                else if (NightFell != null)
                {
                    NightFell();
                }
            }
        }

        /// <summary>Jumps the clock, e.g. sleeping in a bed until dawn. Fires the crossed events.</summary>
        public void SkipTo(float hour)
        {
            float target = MathUtil.Repeat(hour, HoursPerDay);
            float hours = HoursUntil(TimeOfDay, target);
            if (hours <= 0f)
            {
                hours = HoursPerDay;
            }

            // Convert the requested jump into real seconds so Tick's event bookkeeping still runs.
            Tick(HoursToSeconds(hours));
        }

        /// <summary>Restores a save without emitting dawn/dusk events.</summary>
        public void Restore(float timeOfDay, int dayNumber)
        {
            TimeOfDay = MathUtil.Repeat(timeOfDay, HoursPerDay);
            DayNumber = dayNumber < 1 ? 1 : dayNumber;
        }

        private float HoursPerSecond(bool night)
        {
            float span = night
                ? SpanHours(nightStartHour, dayStartHour)
                : SpanHours(dayStartHour, nightStartHour);
            float duration = night ? NightDurationSeconds : DayDurationSeconds;
            return span / duration;
        }

        private float HoursToSeconds(float hours)
        {
            // Walks the requested span segment by segment, since day and night run at different rates.
            float seconds = 0f;
            float cursor = TimeOfDay;
            float left = hours;
            int guard = 0;

            while (left > MathUtil.Epsilon && guard++ < 64)
            {
                bool night = !IsBetween(cursor, dayStartHour, nightStartHour);
                float boundary = night ? dayStartHour : nightStartHour;
                float toBoundary = HoursUntil(cursor, boundary);
                float rate = HoursPerSecond(night);

                if (toBoundary >= left)
                {
                    seconds += left / rate;
                    return seconds;
                }

                seconds += toBoundary / rate;
                cursor = boundary;
                left -= toBoundary;
            }

            return seconds;
        }

        /// <summary>Hours from <paramref name="from"/> forward to <paramref name="to"/>, wrapping midnight.</summary>
        private static float HoursUntil(float from, float to)
        {
            float delta = MathUtil.Repeat(to - from, HoursPerDay);
            // Sitting exactly on the boundary means a whole lap to reach it again.
            return delta <= MathUtil.Epsilon ? HoursPerDay : delta;
        }

        private static float SpanHours(float from, float to)
        {
            float delta = MathUtil.Repeat(to - from, HoursPerDay);
            return delta <= MathUtil.Epsilon ? HoursPerDay : delta;
        }

        private static bool IsBetween(float hour, float start, float end)
        {
            return MathUtil.Repeat(hour - start, HoursPerDay) < SpanHours(start, end);
        }

        private static float Progress(float hour, float start, float end)
        {
            float span = SpanHours(start, end);
            return MathUtil.Clamp01(MathUtil.Repeat(hour - start, HoursPerDay) / span);
        }
    }
}
