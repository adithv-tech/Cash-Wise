using Islebound.Core.Maths;
using UnityEngine;

namespace Islebound.Unity
{
    /// <summary>Bridges the core's engine-agnostic <see cref="Vec3"/> and UnityEngine.Vector3.</summary>
    public static class VecConversion
    {
        public static Vector3 ToUnity(this Vec3 value)
        {
            return new Vector3(value.X, value.Y, value.Z);
        }

        public static Vec3 ToCore(this Vector3 value)
        {
            return new Vec3(value.x, value.y, value.z);
        }
    }
}
