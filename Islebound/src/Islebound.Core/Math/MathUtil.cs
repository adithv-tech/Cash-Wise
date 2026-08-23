namespace Islebound.Core.Maths
{
    /// <summary>Small scalar helpers so the core has no dependency on UnityEngine.Mathf.</summary>
    public static class MathUtil
    {
        public const float Epsilon = 1e-5f;
        public const float Deg2Rad = 0.0174532924f;
        public const float Rad2Deg = 57.29578f;

        public static float Clamp(float value, float min, float max)
        {
            if (value < min) { return min; }
            if (value > max) { return max; }
            return value;
        }

        public static float Clamp01(float value) { return Clamp(value, 0f, 1f); }

        public static int ClampInt(int value, int min, int max)
        {
            if (value < min) { return min; }
            if (value > max) { return max; }
            return value;
        }

        public static float Lerp(float a, float b, float t) { return a + ((b - a) * Clamp01(t)); }

        /// <summary>Inverse of <see cref="Lerp"/>: where does <paramref name="value"/> sit in [a, b]?</summary>
        public static float InverseLerp(float a, float b, float value)
        {
            if (Approximately(a, b)) { return 0f; }
            return Clamp01((value - a) / (b - a));
        }

        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (System.Math.Abs(target - current) <= maxDelta) { return target; }
            return current + (System.Math.Sign(target - current) * maxDelta);
        }

        public static bool Approximately(float a, float b) { return System.Math.Abs(a - b) < Epsilon; }

        public static float Max(float a, float b) { return a > b ? a : b; }

        public static float Min(float a, float b) { return a < b ? a : b; }

        public static float Abs(float a) { return a < 0f ? -a : a; }

        /// <summary>Wraps a value into [0, length), used for the 24-hour world clock.</summary>
        public static float Repeat(float value, float length)
        {
            if (length <= 0f) { return 0f; }
            float result = value - ((float)System.Math.Floor(value / length) * length);
            return Clamp(result, 0f, length);
        }
    }
}
