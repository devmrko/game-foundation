using System.Collections.Generic;

namespace GameFoundation.Core.View
{
    /// <summary>Screen rectangle in pixels. <see cref="Valid"/> false means the item has no label on screen.</summary>
    public struct ScreenBox
    {
        public float X, Y, Width, Height;
        public bool Valid;

        public ScreenBox(float x, float y, float width, float height)
        {
            X = x; Y = y; Width = width; Height = height; Valid = true;
        }

        public bool Overlaps(ScreenBox o, float pad)
        {
            return X - pad < o.X + o.Width && o.X < X + Width + pad && Y - pad < o.Y + o.Height && o.Y < Y + Height + pad;
        }
    }

    /// <summary>
    /// Keeps floating labels (name tags over characters) readable: given boxes in priority order, a label is shown only
    /// if it does not overlap a label already shown. Items without a box are always allowed.
    /// </summary>
    public static class LabelDeclutter
    {
        /// <summary>Fills <paramref name="visible"/> (same order as <paramref name="boxes"/>).</summary>
        public static void Resolve(IReadOnlyList<ScreenBox> boxes, IList<bool> visible, float pad = 2f)
        {
            var shown = new List<ScreenBox>(boxes.Count);
            for (var i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (!b.Valid) { visible[i] = true; continue; }
                var free = true;
                foreach (var s in shown) if (s.Overlaps(b, pad)) { free = false; break; }
                visible[i] = free;
                if (free) shown.Add(b);
            }
        }
    }
}
