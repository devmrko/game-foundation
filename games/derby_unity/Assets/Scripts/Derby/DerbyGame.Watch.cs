using System.Collections.Generic;
using GameFoundation.Core.View;
using GameFoundation.Unity;
using UnityEngine;

/// <summary>
/// Drag to look along the field (Foundation <see cref="DragStepper"/>): during a race, dragging right moves the camera
/// toward the leader, left toward the back, one place per tenth of the screen width, starting from my horse. The view
/// returns to the automatic broadcast 4 s after the last touch. Camera only, so rooms are unaffected.
/// </summary>
public sealed partial class DerbyGame
{
    private readonly DragStepper _watch = new DragStepper { Direction = -1, HoldSeconds = 4f };

    /// <summary>Reads the drag and points the camera; returns the caption to show while watching, or null.</summary>
    private string WatchInput(List<int> order)
    {
        _watch.StepPixels = Mathf.Max(40f, Screen.width / 10f);
        var began = Input.GetMouseButtonDown(0) && !PointerInput.OverUi();
        var place = _watch.Update(began, Input.GetMouseButton(0), Input.mousePosition.x, Time.time, order.Count, MyRank(order));
        if (place < 0)
        {
            _camera.Follow(null);
            return null;
        }
        _camera.Follow(HorseOf(order[place]));
        var edge = place == 0 ? "선두" : place == order.Count - 1 ? "꼴찌" : $"{place + 1}위";
        return $"◀ 뒤  ·  {edge} {order[place]}번 {NameOf(order[place])}  ·  앞 ▶";
    }

    /// <summary>Starting place for a drag: my horse if I bet, otherwise the leader.</summary>
    private float MyRank(List<int> order)
    {
        foreach (var b in _bets)
            if (b.Me)
                for (var i = 0; i < order.Count; i++)
                    if (order[i] == b.Number) return i;
        return 0f;
    }

    private void ResetWatch()
    {
        _watch.Reset();
        _camera.Follow(null);
    }
}
