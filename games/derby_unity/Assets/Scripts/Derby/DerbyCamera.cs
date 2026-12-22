using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Broadcast-style camera director. Shots: paddock orbit, start, side broadcast, chase, close-up on an event,
/// alongside the leader in the home straight, and a winner orbit. Event close-ups come from the race events'
/// tension values; the game passes horses each frame.
/// </summary>
public sealed class DerbyCamera : MonoBehaviour
{
    public enum Shot { Paddock, Start, Broadcast, Chase, Closeup, Stretch, Winner }

    public Shot Current { get; private set; } = Shot.Paddock;
    public string Caption { get; private set; } = string.Empty;

    private Camera _cam;
    private Vector3 _pos;
    private Vector3 _look;
    private Vector3 _vel;
    private float _shotTime;
    private float _closeUntil;
    private DerbyHorse _focus;
    private DerbyHorse _focus2;
    private float _orbit;
    private bool _snap = true;

    public void Init(Camera cam)
    {
        _cam = cam;
        _cam.fieldOfView = 50f;
        _cam.nearClipPlane = 0.3f;
        _cam.farClipPlane = 2000f;
    }

    public void SetShot(Shot shot, bool snap = false)
    {
        if (shot != Current) _shotTime = 0f;
        Current = shot;
        if (snap) _snap = true;
    }

    /// <summary>Close-up on one horse (or a pair) for a few seconds, unless the home-straight shot is running.</summary>
    public void Closeup(DerbyHorse horse, DerbyHorse other, float seconds, string caption)
    {
        if (Current == Shot.Stretch || Current == Shot.Winner || horse == null) return;
        _focus = horse;
        _focus2 = other;
        _closeUntil = Time.time + seconds;
        Caption = caption;
        SetShot(Shot.Closeup);
    }

    private DerbyHorse _follow;

    /// <summary>Player-chosen horse to watch (drag on the race screen); null returns to the automatic broadcast.</summary>
    public void Follow(DerbyHorse horse)
    {
        _follow = horse;
    }

    public void Tick(IReadOnlyList<DerbyHorse> horses, DerbyHorse leader, DerbyHorse winner, bool racing, float dt)
    {
        _shotTime += dt;
        Vector3 pos, look;
        var lead = leader != null ? leader : horses[0];
        var s = lead.Distance;
        var fwd = DerbyTrackMath.Forward(s);
        var outward = DerbyTrackMath.Outward(s);
        var pack = PackCenter(horses, lead);

        if (racing && Current == Shot.Closeup && Time.time > _closeUntil) SetShot(Shot.Broadcast);
        if (racing && Current != Shot.Winner && DerbyTrackMath.Lap - s < 330f && s > 800f) SetShot(Shot.Stretch);
        if (racing && (Current == Shot.Broadcast || Current == Shot.Chase) && Current != Shot.Stretch)
        {
            if (Current == Shot.Broadcast && _shotTime > 11f) SetShot(Shot.Chase);
            else if (Current == Shot.Chase && _shotTime > 6f) SetShot(Shot.Broadcast);
        }
        if (racing && Current == Shot.Start && _shotTime > 5f) SetShot(Shot.Broadcast);

        var follow = racing && _follow != null && Current != Shot.Winner ? _follow : null;
        switch (follow != null ? (Shot)(-1) : Current)
        {
            case (Shot)(-1):
            {
                // Beside and a little behind the chosen horse, looking ahead along the track.
                var target = follow.TrackPos;
                var ff = DerbyTrackMath.Forward(follow.Distance);
                var fo = DerbyTrackMath.Outward(follow.Distance);
                pos = target + fo * 8f + Vector3.up * 3.6f - ff * 5f;
                look = target + ff * 4f + Vector3.up * 1.3f;
                break;
            }
            case Shot.Paddock:
            {
                _orbit += dt * 0.12f;
                var gate = DerbyTrackMath.Horse(-2f, 3.5f);
                pos = gate + new Vector3(Mathf.Cos(_orbit), 0, Mathf.Sin(_orbit)) * 17f + Vector3.up * 6.5f;
                look = gate + Vector3.up * 1.5f;
                break;
            }
            case Shot.Start:
            {
                var p = DerbyTrackMath.Horse(8f + _shotTime * 14f, -4f);
                pos = p + Vector3.up * 5f + DerbyTrackMath.Forward(_shotTime * 14f) * 6f;
                look = pack + Vector3.up * 1.2f;
                break;
            }
            case Shot.Chase:
                pos = pack - fwd * 20f + Vector3.up * 7.5f + outward * 5f;
                look = pack + fwd * 10f + Vector3.up * 1f;
                break;
            case Shot.Closeup:
            {
                var f = _focus;
                var target = _focus2 != null ? (f.TrackPos + _focus2.TrackPos) * 0.5f : f.TrackPos;
                var fo = DerbyTrackMath.Forward(f.Distance);
                var no = DerbyTrackMath.Outward(f.Distance);
                pos = target + no * 9f + Vector3.up * 3.2f + fo * 4f;
                look = target + Vector3.up * 1.5f + fo * 1.5f;
                break;
            }
            case Shot.Stretch:
            {
                var target = lead.TrackPos;
                pos = target + outward * 17f + Vector3.up * 4.5f + fwd * 9f;
                look = pack + Vector3.up * 1.4f;
                break;
            }
            case Shot.Winner:
            {
                var w = winner != null ? winner : lead;
                _orbit += dt * 0.35f;
                var c = w.TrackPos;
                pos = c + new Vector3(Mathf.Cos(_orbit), 0, Mathf.Sin(_orbit)) * 9f + Vector3.up * 3.5f;
                look = c + Vector3.up * 1.6f;
                break;
            }
            default:
                pos = pack + outward * 30f + Vector3.up * 11f - fwd * 6f;
                look = pack + fwd * 5f + Vector3.up * 1f;
                break;
        }

        if (_snap)
        {
            _pos = pos;
            _look = look;
            _vel = Vector3.zero;
            _snap = false;
        }
        else if (follow != null)
        {
            // The horses cover about 26 m a second; SmoothDamp would trail far behind. Close most of the gap each frame.
            var k = 1f - Mathf.Exp(-dt * 10f);
            _pos = Vector3.Lerp(_pos, pos, k);
            _look = Vector3.Lerp(_look, look, k);
            _vel = Vector3.zero;
        }
        else
        {
            var smooth = Current == Shot.Closeup ? 0.35f : Current == Shot.Stretch ? 0.25f : 0.6f;
            _pos = Vector3.SmoothDamp(_pos, pos, ref _vel, smooth, 400f, dt);
            _look = Vector3.Lerp(_look, look, 1f - Mathf.Exp(-dt * 6f));
        }
        // Portrait screens are narrow: widen the view so the field is not cut off at the sides (about 31 deg across).
        _cam.fieldOfView = _cam.aspect < 1f ? 62f : 50f;
        _cam.transform.position = _pos;
        _cam.transform.rotation = Quaternion.LookRotation(_look - _pos, Vector3.up);
        if (Current != Shot.Closeup) Caption = string.Empty;
    }

    /// <summary>Average position of the horses within 30 m of the leader.</summary>
    private static Vector3 PackCenter(IReadOnlyList<DerbyHorse> horses, DerbyHorse lead)
    {
        var sum = Vector3.zero;
        var n = 0;
        foreach (var h in horses)
        {
            if (lead.Distance - h.Distance > 30f) continue;
            sum += h.TrackPos;
            n++;
        }
        return n > 0 ? sum / n : lead.TrackPos;
    }
}
