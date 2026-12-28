using System.Collections.Generic;
using GameFoundation.Core.View;

namespace GameFoundation.Core.Tests
{
    internal static partial class Program
    {
        private static void RunViewChecks()
        {
            // Drag to step: 8 places, start from place 2, 40 px per place, dragging right goes toward place 0.
            var d = new DragStepper { StepPixels = 40f, Direction = -1, HoldSeconds = 4f };
            Check(d.Update(false, false, 0f, 0f, 8, 2f) == -1, "drag: nothing chosen before any drag");
            Check(d.Update(true, true, 100f, 0.0f, 8, 2f) == -1, "drag: a press alone chooses nothing");
            Check(d.Update(false, true, 108f, 0.1f, 8, 2f) == -1, "drag: movement under the start distance is a tap");
            Check(d.Update(false, true, 180f, 0.2f, 8, 2f) == 0, "drag: 80 px right from place 2 reaches place 0");
            Check(d.Update(false, true, 400f, 0.3f, 8, 2f) == 0, "drag: clamps at the first place");
            Check(d.Update(false, true, -300f, 0.4f, 8, 2f) == 7, "drag: clamps at the last place");
            Check(d.Update(false, false, -300f, 0.5f, 8, 2f) == 7 && !d.Dragging, "drag: choice stays after release");
            Check(d.Update(true, true, 0f, 2.0f, 8, 2f) == 7, "drag: a new press continues from the current choice");
            Check(d.Update(false, true, 45f, 2.1f, 8, 2f) == 6, "drag: one step from the kept choice");
            d.Update(false, false, 45f, 2.2f, 8, 2f);
            Check(d.Update(false, false, 45f, 6.1f, 8, 2f) == 6, "drag: kept within the hold time");
            Check(d.Update(false, false, 45f, 6.3f, 8, 2f) == -1, "drag: cleared after the hold time");
            d.Update(true, true, 0f, 7f, 8, 2f); d.Update(false, true, 60f, 7.1f, 8, 2f); d.Reset();
            Check(d.Update(false, false, 0f, 7.2f, 8, 2f) == -1, "drag: reset clears the choice");
            var up = new DragStepper { StepPixels = 50f };
            up.Update(true, true, 0f, 0f, 5, 0f);
            Check(up.Update(false, true, 100f, 0.1f, 5, 0f) == 2, "drag: direction +1 raises the index to the right");
            Check(up.Update(false, true, 0f, 0.2f, 0, 0f) == -1, "drag: empty list chooses nothing");

            RunMotionChecks();

            // Labels: priority order, overlapping ones hidden, items without a box always allowed.
            var boxes = new List<ScreenBox>
            {
                new ScreenBox(100, 100, 80, 20),
                new ScreenBox(150, 105, 80, 20),
                default,
                new ScreenBox(300, 100, 80, 20),
                new ScreenBox(100, 121, 80, 20),
            };
            var visible = new bool[boxes.Count];
            LabelDeclutter.Resolve(boxes, visible, 2f);
            Check(visible[0], "labels: first in priority is shown");
            Check(!visible[1], "labels: overlapping lower priority is hidden");
            Check(visible[2], "labels: item without a box is allowed");
            Check(visible[3], "labels: separate label is shown");
            Check(!visible[4], "labels: touching within the padding is hidden");
            LabelDeclutter.Resolve(boxes, visible, 0f);
            Check(visible[4], "labels: without padding the 1 px gap is enough");
        }
    }
}
