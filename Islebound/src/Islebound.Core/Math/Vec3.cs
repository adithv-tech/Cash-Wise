using System;
using System.Globalization;

namespace Islebound.Core.Maths
{
    /// <summary>
    /// Minimal engine-agnostic 3D vector. Y is up, matching the Unity/UE convention used
    /// throughout the GDD (wind vectors, glide decay, surface normals).
    /// The core simulation deliberately avoids UnityEngine types so it can be unit tested
    /// head-less; the Unity adapter layer converts to and from <c>UnityEngine.Vector3</c>.
    /// </summary>
    public struct Vec3 : IEquatable<Vec3>
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vec3 Zero { get { return new Vec3(0f, 0f, 0f); } }
        public static Vec3 One { get { return new Vec3(1f, 1f, 1f); } }
        public static Vec3 Up { get { return new Vec3(0f, 1f, 0f); } }
        public static Vec3 Down { get { return new Vec3(0f, -1f, 0f); } }
        public static Vec3 Forward { get { return new Vec3(0f, 0f, 1f); } }
        public static Vec3 Right { get { return new Vec3(1f, 0f, 0f); } }

        public float SqrMagnitude { get { return (X * X) + (Y * Y) + (Z * Z); } }

        public float Magnitude { get { return (float)System.Math.Sqrt(SqrMagnitude); } }

        /// <summary>Unit-length copy, or <see cref="Zero"/> when the vector is degenerate.</summary>
        public Vec3 Normalized
        {
            get
            {
                float m = Magnitude;
                if (m <= MathUtil.Epsilon)
                {
                    return Zero;
                }

                return new Vec3(X / m, Y / m, Z / m);
            }
        }

        /// <summary>Horizontal (XZ) component, used by ground movement and sailing.</summary>
        public Vec3 Flat { get { return new Vec3(X, 0f, Z); } }

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator -(Vec3 a) { return new Vec3(-a.X, -a.Y, -a.Z); }
        public static Vec3 operator *(Vec3 a, float s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator *(float s, Vec3 a) { return a * s; }
        public static Vec3 operator /(Vec3 a, float s) { return new Vec3(a.X / s, a.Y / s, a.Z / s); }

        public static float Dot(Vec3 a, Vec3 b) { return (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z); }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(
                (a.Y * b.Z) - (a.Z * b.Y),
                (a.Z * b.X) - (a.X * b.Z),
                (a.X * b.Y) - (a.Y * b.X));
        }

        public static float Distance(Vec3 a, Vec3 b) { return (a - b).Magnitude; }

        public static Vec3 Lerp(Vec3 a, Vec3 b, float t)
        {
            t = MathUtil.Clamp01(t);
            return new Vec3(
                a.X + ((b.X - a.X) * t),
                a.Y + ((b.Y - a.Y) * t),
                a.Z + ((b.Z - a.Z) * t));
        }

        /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxDelta"/>.</summary>
        public static Vec3 MoveTowards(Vec3 current, Vec3 target, float maxDelta)
        {
            Vec3 delta = target - current;
            float distance = delta.Magnitude;
            if (distance <= maxDelta || distance <= MathUtil.Epsilon)
            {
                return target;
            }

            return current + ((delta / distance) * maxDelta);
        }

        /// <summary>Clamps the vector's length, leaving direction untouched.</summary>
        public static Vec3 ClampMagnitude(Vec3 v, float maxLength)
        {
            float sqr = v.SqrMagnitude;
            if (sqr <= maxLength * maxLength)
            {
                return v;
            }

            return v.Normalized * maxLength;
        }

        /// <summary>Removes the component of <paramref name="v"/> that points along <paramref name="normal"/>.</summary>
        public static Vec3 ProjectOnPlane(Vec3 v, Vec3 normal)
        {
            Vec3 n = normal.Normalized;
            return v - (n * Dot(v, n));
        }

        public bool Equals(Vec3 other)
        {
            return MathUtil.Approximately(X, other.X)
                && MathUtil.Approximately(Y, other.Y)
                && MathUtil.Approximately(Z, other.Z);
        }

        public override bool Equals(object obj) { return obj is Vec3 && Equals((Vec3)obj); }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Z.GetHashCode();
                return hash;
            }
        }

        public override string ToString()
        {
            return string.Format(
                CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}, {2:0.###})", X, Y, Z);
        }
    }
}
