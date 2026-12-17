using System;

namespace MuseDelphi.Designer.Core
{
    /// <summary>
    /// Pure resize-handle hit testing, shared by the canvas and
    /// the conformance harness. Handles are drawn on the selection
    /// border, which sits <see cref="BorderInflate"/> pixels
    /// outside the control bounds, so their centers are outside
    /// the control itself. Hit testing must therefore be done in
    /// the parent/surface coordinate space against the handle
    /// centers with a generous tolerance, not as an edge band
    /// inside the control: a click exactly on a drawn handle
    /// lands on the surface or a neighbouring control, never on
    /// the selected control.
    ///
    /// Handle indices: 0..7 = NW, N, NE, E, SE, S, SW, W.
    /// </summary>
    public static class HandleHitTest
    {
        /// <summary>Selection border offset outside the bounds.</summary>
        public const int BorderInflate = 3;

        /// <summary>Default hit tolerance around a handle center.</summary>
        public const int DefaultTolerance = 7;

        /// <summary>
        /// Which handle of the rectangle (x, y, width, height) the
        /// point (px, py) hits, or -1. All coordinates are in the
        /// same space (the control's parent/surface space). When
        /// several handles are within tolerance (small controls),
        /// the nearest center wins.
        /// </summary>
        public static int Hit(int x, int y, int width, int height,
            int px, int py, int tolerance)
        {
            int left = x - BorderInflate;
            int top = y - BorderInflate;
            int right = x + width + BorderInflate;
            int bottom = y + height + BorderInflate;
            int midX = (left + right) / 2;
            int midY = (top + bottom) / 2;
            int[] cx = { left, midX, right, right,
                right, midX, left, left };
            int[] cy = { top, top, top, midY,
                bottom, bottom, bottom, midY };
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                int dx = Math.Abs(px - cx[i]);
                int dy = Math.Abs(py - cy[i]);
                if (dx > tolerance || dy > tolerance) continue;
                int distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }

        public static int Hit(int x, int y, int width, int height,
            int px, int py)
        {
            return Hit(x, y, width, height, px, py,
                DefaultTolerance);
        }
    }
}
