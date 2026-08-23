using Islebound.Core.Maths;

namespace Islebound.Core.Locomotion
{
    /// <summary>
    /// One frame of player input, already normalised by the input layer. The core never reads a
    /// device directly, so the same machine drives the player, a replay, and the AI test harness.
    /// </summary>
    public struct MovementIntent
    {
        /// <summary>Stick/WASD axis. X strafes, Z is forward. Magnitude is clamped to 1.</summary>
        public Vec3 MoveAxis;

        /// <summary>Camera yaw in degrees; move input is resolved relative to it.</summary>
        public float CameraYawDegrees;

        /// <summary>Camera pitch in degrees. Gliding uses it to trade altitude for speed.</summary>
        public float CameraPitchDegrees;

        public bool SprintHeld;
        public bool JumpPressed;

        /// <summary>Held to grab and stay on a climbable surface.</summary>
        public bool ClimbHeld;

        /// <summary>Held (or pressed while airborne) to deploy the glider.</summary>
        public bool GlideHeld;

        /// <summary>Held to dive below the surface while swimming.</summary>
        public bool DiveHeld;

        /// <summary>Leaves the helm, drops off a wall, or folds the glider.</summary>
        public bool DismountPressed;

        public static MovementIntent None { get { return new MovementIntent(); } }

        /// <summary>Move axis clamped to unit length so diagonals are not faster.</summary>
        public Vec3 ClampedMoveAxis { get { return Vec3.ClampMagnitude(MoveAxis, 1f); } }

        public bool HasMoveInput { get { return MoveAxis.SqrMagnitude > 0.0001f; } }

        /// <summary>Rotates the local move axis into world space using the camera yaw.</summary>
        public Vec3 WorldMoveDirection()
        {
            Vec3 axis = ClampedMoveAxis;
            if (axis.SqrMagnitude <= MathUtil.Epsilon)
            {
                return Vec3.Zero;
            }

            float yaw = CameraYawDegrees * MathUtil.Deg2Rad;
            float sin = (float)System.Math.Sin(yaw);
            float cos = (float)System.Math.Cos(yaw);

            // Standard Y-axis rotation of the (X, Z) pair.
            return new Vec3(
                (axis.X * cos) + (axis.Z * sin),
                0f,
                (axis.Z * cos) - (axis.X * sin));
        }
    }
}
