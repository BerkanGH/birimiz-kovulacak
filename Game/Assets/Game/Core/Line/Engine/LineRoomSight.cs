using System;

namespace BirimizKovulacak.Core
{
    /// <summary>
    /// Shared rooms (docs/V6_SHARED_ROOMS.md): the geometry of "who saw what", Unity-free so it is testable. An observer
    /// at <c>(ex, ey, ez)</c> looking along yaw (degrees clockwise from +z, like the rooms) and pitch (degrees, down +)
    /// sees a point when it is closer than <see cref="LineConfig.RoomSightRange"/> and within the view cone of
    /// <see cref="LineConfig.RoomSightHalfAngle"/>. Walls and furniture are the host's raycast on top of this
    /// (<c>CountRoom.Sees</c>).
    /// </summary>
    public static class LineRoomSight
    {
        public static bool InCone(double ex, double ey, double ez, double yawDeg, double pitchDeg, double tx, double ty, double tz, double halfAngleDeg, double range)
        {
            double dx = tx - ex, dy = ty - ey, dz = tz - ez;
            double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (dist > range) return false;
            if (dist < 1e-6) return true;
            double yaw = yawDeg * Math.PI / 180.0, pitch = pitchDeg * Math.PI / 180.0;
            // forward: yaw around +y (clockwise from +z seen from above), pitch down +
            double fx = Math.Sin(yaw) * Math.Cos(pitch), fy = -Math.Sin(pitch), fz = Math.Cos(yaw) * Math.Cos(pitch);
            double cos = (fx * dx + fy * dy + fz * dz) / dist;
            return cos >= Math.Cos(halfAngleDeg * Math.PI / 180.0) - 1e-9;
        }

        /// <summary>Yaw (degrees, clockwise from +z) that faces from <paramref name="fx"/>, <paramref name="fz"/> toward the target.</summary>
        public static double YawTo(double fx, double fz, double tx, double tz)
        {
            return Math.Atan2(tx - fx, tz - fz) * 180.0 / Math.PI;
        }
    }
}
