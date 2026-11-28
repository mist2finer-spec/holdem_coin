using UnityEngine;

namespace IslandGame
{
    // Zone combat camera spike (2026-11-25): walk direction of the zone path on the ground (world x, z) at a hero x.
    // The kernel moves the lane hero along x and puts z on the path centre (MountRoute.CenterZ: straight segments between
    // the map path points), so the real walk direction for +x is the direction of the segment under the hero.
    // Points are copied once per map (Load); TangentAt allocates nothing.
    public sealed class PathTangentSampler
    {
        float[] xs = new float[0];
        float[] zs = new float[0];
        int count;

        public int Count => count;

        // x, z in metres, sorted by x (the kernel path order).
        public void Load(float[] pointX, float[] pointZ, int pointCount)
        {
            if (xs.Length < pointCount)
            {
                xs = new float[pointCount];
                zs = new float[pointCount];
            }

            for (int i = 0; i < pointCount; i++)
            {
                xs[i] = pointX[i];
                zs[i] = pointZ[i];
            }

            count = pointCount;
        }

        public void Clear()
        {
            count = 0;
        }

        // Unit (dx, dz) of the segment that holds x, the same segment CenterZ uses (first point with px >= x).
        // Before the path: the first segment; past it: the last. Fewer than two points: +x.
        public Vector2 TangentAt(float x)
        {
            if (count < 2)
            {
                return Vector2.right;
            }

            int i = 1;
            while (i < count - 1 && xs[i] < x)
            {
                i++;
            }

            var d = new Vector2(xs[i] - xs[i - 1], zs[i] - zs[i - 1]);
            if (d.x <= 1e-5f)
            {
                return Vector2.right;
            }

            return d.normalized;
        }

        // Ground yaw of the path in degrees, the BattleCameraController convention (yaw 0 looks along +z; +x path = 0).
        // A path turning toward +z (dz > 0) gives a negative yaw so the camera turns with it.
        public static float YawOf(Vector2 tangent)
        {
            return -Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
        }
    }
}
