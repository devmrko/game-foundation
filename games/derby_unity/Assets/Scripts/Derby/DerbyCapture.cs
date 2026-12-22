using System.Collections;
using GameFoundation.Unity;
using UnityEngine;

/// <summary>
/// Automated playthrough for review: with -derby-capture (desktop) or "derby-capture" in the page URL (WebGL) it presses the same buttons a player would
/// (start, pick 3, raise stake, confirm), screenshots each screen and several race moments, then quits.
/// </summary>
public sealed class DerbyCapture : MonoBehaviour
{
    private string _dir;
    private DerbyGame _game;
    private DerbyCamera _cam;
    private bool _dragShot;
    private bool _closeupShot;
    private bool _stretchShot;
    private bool _fallShot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!CaptureProbe.Requested("derby-capture")) return;
        if (DerbyPhysicsLab.Requested) return;
        new GameObject("DerbyCapture").AddComponent<DerbyCapture>();
    }

    private IEnumerator Start()
    {
        _dir = CaptureProbe.Folder("derby-capture");
        PlayerPrefs.DeleteKey("derby.wallet");
        yield return new WaitForSeconds(1.5f);
        _game = FindAnyObjectByType<DerbyGame>();
        _cam = FindAnyObjectByType<DerbyCamera>();
        var room = Param("derby-room");
        if (room.Length > 0) { yield return Room(room, Param("derby-name")); yield break; }
        Shot("01-title");
        yield return new WaitForSeconds(0.5f);
        _game.UiName("민트");
        _game.UiStart();
        yield return new WaitForSeconds(1.0f);
        Shot("02-paddock");
        _game.UiPick(3);
        _game.UiStake(200);
        yield return new WaitForSeconds(1.0f);
        Shot("03-picked");
        _game.UiConfirm();
        yield return new WaitForSeconds(1.0f);
        Shot("04-countdown");
        var start = Time.time;
        float[] marks = { 4f, 10f, 22f, 34f, 46f, 55f };
        var next = 0;
        while (_game.Current != DerbyGame.Phase.Result && Time.time - start < 120f)
        {
            var t = Time.time - start;
            if (next < marks.Length && t >= marks[next]) Shot($"05-race-{marks[next++]:00}s");
            if (!_closeupShot && _cam.Current == DerbyCamera.Shot.Closeup && t > 5f) { _closeupShot = true; yield return new WaitForSeconds(0.8f); Shot("06-closeup"); }
            if (_game.FellAt > 0f && !_fallShot)
            {
                _fallShot = true;
                yield return new WaitForSeconds(0.5f); Shot("06-fall-a");
                yield return new WaitForSeconds(0.9f); Shot("06-fall-b");
                yield return new WaitForSeconds(1.2f); Shot("06-fall-c");
            }
            if (_cam.Current == DerbyCamera.Shot.Stretch && !_stretchShot) { _stretchShot = true; yield return new WaitForSeconds(2.5f); Shot("07-stretch"); }
            if (!_dragShot && t >= 26f && Param("derby-drag").Length > 0)
            {
                // The capture page answers these lines with a real touch / mouse drag on the canvas.
                _dragShot = true;
                CaptureProbe.Say(Tag, "drag back");
                yield return new WaitForSeconds(1.8f); Shot("09-watch-back");
                CaptureProbe.Say(Tag, "drag front");
                yield return new WaitForSeconds(1.8f); Shot("09-watch-front");
                yield return new WaitForSeconds(5.0f); Shot("09-watch-auto");
            }
            yield return null;
        }
        yield return new WaitForSeconds(1.0f);
        Shot("08-result");
        CaptureProbe.Say(Tag, $"finished in {Time.time - start:0.0}s");
        yield return new WaitForSeconds(1.0f);
        Application.Quit();
    }

    /// <summary>Friend room run: create ("new") or join a code, bet, watch one race, press next, see the second race open.</summary>
    private IEnumerator Room(string room, string name)
    {
        var start = Time.time;
        _game.UiName(name.Length > 0 ? name : "손님");
        if (room == "new") _game.UiCreateRoom(); else _game.UiJoinRoom(room);
        while (_game.RoomCode.Length == 0 && Time.time - start < 15f) yield return null;
        CaptureProbe.Say(Tag, $"room {_game.RoomCode}");
        if (_game.RoomCode.Length == 0) { Shot("r0-failed"); CaptureProbe.Say(Tag, "finished (no room)"); yield break; }
        while (_game.Current != DerbyGame.Phase.Paddock && Time.time - start < 20f) yield return null;
        yield return new WaitForSeconds(1.0f);
        Shot("r1-paddock");
        yield return new WaitForSeconds(room == "new" ? 15f : 2f);
        _game.UiPick(1 + Mathf.Abs(name.GetHashCode()) % 8);
        _game.UiStake(100);
        _game.UiConfirm();
        yield return new WaitForSeconds(1.5f);
        Shot("r2-bet");
        while (_game.Current != DerbyGame.Phase.Racing && Time.time - start < 90f) yield return null;
        var raceAt = Time.time;
        float[] marks = { 6f, 30f };
        var next = 0;
        while (_game.Current != DerbyGame.Phase.Result && Time.time - start < 200f)
        {
            if (next < marks.Length && Time.time - raceAt >= marks[next]) Shot($"r3-race-{marks[next++]:00}s");
            yield return null;
        }
        yield return new WaitForSeconds(1.0f);
        Shot("r4-result");
        yield return new WaitForSeconds(2.0f);
        _game.UiNext();
        yield return new WaitForSeconds(0.5f);
        Shot("r5-ready");
        while (_game.Current != DerbyGame.Phase.Paddock && Time.time - start < 240f) yield return null;
        yield return new WaitForSeconds(1.0f);
        Shot("r6-next-race");
        CaptureProbe.Say(Tag, $"finished in {Time.time - start:0.0}s");
    }

    private const string Tag = "DerbyCapture";

    private static string Param(string key) => CaptureProbe.Param(key);

    private void Shot(string name) => CaptureProbe.Shot(Tag, _dir, name);

}
