using System;

namespace GameFoundation.Core
{
    /// <summary>
    /// Pure 2D swept circle-vs-AABB contact math for deterministic headless authority simulation.
    /// </summary>
    public static class RaceCollision2D
    {
        public static double SweptCircleRectFraction(
            double x0, double y0, double x1, double y1, double radius,
            double rx, double ry, double halfW, double halfH)
        {
            bool Overlaps(double cx, double cy)
            {
                var closestX = Clamp(cx, rx - halfW, rx + halfW);
                var closestY = Clamp(cy, ry - halfH, ry + halfH);
                var dx = cx - closestX;
                var dy = cy - closestY;
                return dx * dx + dy * dy <= radius * radius;
            }

            if (Overlaps(x0, y0)) return 0.0;
            const int samples = 16;
            var hitStep = -1;
            for (var i = 1; i <= samples; i++)
            {
                var t = (double)i / samples;
                if (Overlaps(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
                {
                    hitStep = i;
                    break;
                }
            }
            if (hitStep < 0) return -1.0;

            var low = (double)(hitStep - 1) / samples;
            var high = (double)hitStep / samples;
            for (var i = 0; i < 12; i++)
            {
                var mid = (low + high) * 0.5;
                if (Overlaps(x0 + (x1 - x0) * mid, y0 + (y1 - y0) * mid)) high = mid;
                else low = mid;
            }
            return high;
        }

        public static double Clamp(double v, double min, double max) => v < min ? min : (v > max ? max : v);

        public static double MoveToward(double current, double target, double maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }
    }
}
