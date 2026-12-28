using System;

namespace GameFoundation.Core.View
{
    /// <summary>
    /// Turns a horizontal drag into a stepped choice among <c>count</c> items (for example race places: drag to look at
    /// another runner). The choice starts from <c>origin</c>, moves one item per <see cref="StepPixels"/> of drag, stays
    /// while the pointer is down and for <see cref="HoldSeconds"/> after release, then clears (index -1). Engine free:
    /// the caller feeds pointer state each frame.
    /// </summary>
    public sealed class DragStepper
    {
        /// <summary>Pixels of drag per item. Set from the screen width by the caller.</summary>
        public float StepPixels = 40f;

        /// <summary>Movement in pixels before a press counts as a drag (taps do nothing).</summary>
        public float StartPixels = 12f;

        /// <summary>Seconds the choice stays after the pointer is released.</summary>
        public float HoldSeconds = 4f;

        /// <summary>+1: dragging right raises the index. -1: dragging right lowers it (toward item 0).</summary>
        public int Direction = 1;

        private bool _down, _moved;
        private float _startX, _base, _value = -1f, _until;

        /// <summary>True while a drag is in progress.</summary>
        public bool Dragging => _down && _moved;

        /// <summary>
        /// Feed one frame. <paramref name="began"/>: the pointer went down this frame on free space (not on UI).
        /// <paramref name="down"/>: the pointer is held. Returns the chosen index, or -1 when nothing is chosen.
        /// </summary>
        public int Update(bool began, bool down, float x, float now, int count, float origin)
        {
            if (count <= 0) { Reset(); return -1; }
            if (began)
            {
                _down = true;
                _moved = false;
                _startX = x;
                _base = _value >= 0f ? _value : origin;
            }
            if (_down && down)
            {
                var dx = x - _startX;
                if (Math.Abs(dx) > StartPixels) _moved = true;
                if (_moved)
                {
                    _value = Clamp(_base + Direction * dx / Math.Max(1f, StepPixels), 0f, count - 1);
                    _until = now + HoldSeconds;
                }
            }
            if (_down && !down) _down = false;
            if (_value < 0f || (!_down && now > _until)) { _value = -1f; return -1; }
            return (int)Clamp((float)Math.Round(_value, MidpointRounding.AwayFromZero), 0f, count - 1);
        }

        /// <summary>Drops the choice and any drag in progress.</summary>
        public void Reset()
        {
            _down = false;
            _moved = false;
            _value = -1f;
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
