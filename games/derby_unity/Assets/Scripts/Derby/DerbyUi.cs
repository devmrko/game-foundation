using System;
using System.Collections.Generic;
using GameFoundation.Unity;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Screens of the derby game, built with the foundation's NativeUiSurface helpers.</summary>
public sealed class DerbyUi
{
    public sealed class HorseRow
    {
        public int Number;
        public string Name;
        public string Style;
        public string Jockey;
        public string Paddock;
        public double Odds;
        public float Speed, Stamina, Kick, Break;
        public string Bettors;
        public string Prop;
    }

    public static readonly Color Gold = new Color(1f, 0.82f, 0.29f);
    public static readonly Color Hot = new Color(1f, 0.42f, 0.30f);
    private static readonly Color Shade = new Color(0.04f, 0.12f, 0.08f, 0.86f);
    private static Sprite _circle;

    public Action OnStart, OnConfirm, OnSkip, OnNext, OnSpeed;
    public Action<int> OnPick, OnStake;
    public Action<string> OnName;
    public Action OnCreateRoom;
    public Action<string> OnJoinRoom;
    private Text _roomLine;

    private readonly NativeUiSurface _ui;
    private Text _clock, _toGo, _mine, _speed, _countdown, _caption;
    private RectTransform _bettorPanel;
    private RectTransform _strip;
    private readonly List<Text> _feed = new List<Text>();

    public DerbyUi(Font font)
    {
        _ui = new NativeUiSurface("DerbyUi", font, false, 10);
    }

    public Vector2 Size => _ui.Safe.rect.size;
    private bool Portrait => _ui.Portrait;

    // ---------- helpers ----------
    private static RectTransform Box(Transform parent, Vector2 min, Vector2 max, Vector2 offMin = default, Vector2 offMax = default)
    {
        var r = NativeUiSurface.Rect("Box", parent);
        r.anchorMin = min; r.anchorMax = max; r.offsetMin = offMin; r.offsetMax = offMax;
        return r;
    }

    private static Image Fill(RectTransform r, Color c)
    {
        var im = NativeUiSurface.Image(r, c);
        im.transform.SetAsFirstSibling();
        im.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return im;
    }

    private Text Text(Transform parent, string text, int size, Color color, bool bold, TextAnchor align)
    {
        var t = _ui.Label(parent, text, size, color, bold);
        t.alignment = align;
        return t;
    }

    private static Sprite Circle()
    {
        if (_circle != null) return _circle;
        var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        var px = new Color[64 * 64];
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                var d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f));
                px[y * 64 + x] = new Color(1, 1, 1, Mathf.Clamp01(31f - d));
            }
        tex.SetPixels(px);
        tex.Apply();
        _circle = Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
        return _circle;
    }

    private void Disc(Transform parent, int number, float size, bool ring)
    {
        var holder = NativeUiSurface.Rect("Disc" + number, parent);
        NativeUiSurface.Size(holder, size, size);
        if (ring)
        {
            var g = NativeUiSurface.Rect("Ring", holder);
            NativeUiSurface.Stretch(g);
            g.offsetMin = new Vector2(-3, -3); g.offsetMax = new Vector2(3, 3);
            var gi = g.gameObject.AddComponent<Image>(); gi.sprite = Circle(); gi.color = Gold; gi.raycastTarget = false;
        }
        var c = NativeUiSurface.Rect("Fill", holder);
        NativeUiSurface.Stretch(c);
        var ci = c.gameObject.AddComponent<Image>(); ci.sprite = Circle(); ci.color = DerbyHorse.Silk[number - 1]; ci.raycastTarget = false;
        var t = Text(holder, number.ToString(), Mathf.RoundToInt(size * 0.5f), DerbyHorse.SilkText[number - 1], true, TextAnchor.MiddleCenter);
        NativeUiSurface.Stretch(t.rectTransform);
    }

    private void Clear()
    {
        NativeUiSurface.Clear(_ui.Safe);
        _feed.Clear();
        _strip = null;
        _bettorPanel = null;
        _roomLine = null;
    }

    // ---------- title ----------
    public void ShowTitle(int wallet, string name, string roomCode = "", string message = "")
    {
        Clear();
        _ui.Resize();
        var panel = Box(_ui.Safe, new Vector2(0, 0), new Vector2(1, 0.62f));
        Fill(panel, Shade);
        var col = NativeUiSurface.Column(panel, 28, 10);
        col.childAlignment = TextAnchor.MiddleCenter;
        col.childControlWidth = true;
        Text(panel, "사계 마장", 44, Color.white, true, TextAnchor.MiddleCenter);
        Text(panel, "말을 고르고 포인트를 겁니다. 경주는 자동으로 달립니다.", 18, NativeUiSurface.Muted, false, TextAnchor.MiddleCenter);
        Text(panel, $"보유 포인트 {wallet:N0}", 20, Gold, true, TextAnchor.MiddleCenter);
        var nameRow = NativeUiSurface.Row(panel, 48);
        var ng = nameRow.GetComponent<HorizontalLayoutGroup>();
        ng.childForceExpandWidth = false; ng.childAlignment = TextAnchor.MiddleCenter; ng.spacing = 10;
        NativeUiSurface.Size(Text(nameRow, "내 이름", 17, NativeUiSurface.Muted, false, TextAnchor.MiddleRight).transform, 40, 70);
        var field = _ui.Input(nameRow, "이름 (최대 8자)", 8);
        field.text = name;
        NativeUiSurface.Size(field.transform, 44, 200);
        field.onEndEdit.AddListener(v => OnName?.Invoke(v));
        field.onValueChanged.AddListener(v => OnName?.Invoke(v));
        var row = NativeUiSurface.Row(panel, 56);
        row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        NativeUiSurface.Size(_ui.Button(row, "혼자 하기", () => OnStart?.Invoke(), true).transform, 56, 200);
        NativeUiSurface.Size(_ui.Button(row, "친구 방 만들기", () => OnCreateRoom?.Invoke(), true).transform, 56, 200);

        // Join a friend's room by its 4-letter code (prefilled from ?room=CODE).
        var joinRow = NativeUiSurface.Row(panel, 48);
        var jg = joinRow.GetComponent<HorizontalLayoutGroup>();
        jg.childForceExpandWidth = false; jg.childAlignment = TextAnchor.MiddleCenter; jg.spacing = 10;
        var code = _ui.Input(joinRow, "방 코드", 4);
        code.text = roomCode;
        NativeUiSurface.Size(code.transform, 44, 140);
        NativeUiSurface.Size(_ui.Button(joinRow, "방 들어가기", () => OnJoinRoom?.Invoke(code.text)).transform, 44, 160);
        if (!string.IsNullOrEmpty(message)) Text(panel, message, 16, Hot, true, TextAnchor.MiddleCenter);
    }

    /// <summary>Room status line (code, link, time left); updated every frame without rebuilding the screen.</summary>
    public void SetRoomLine(string text)
    {
        if (_roomLine != null) _roomLine.text = text;
    }

    // ---------- paddock ----------
    public void ShowPaddock(int raceNo, int wallet, IReadOnlyList<HorseRow> rows, int pick, int stake, int budgetLeft, IReadOnlyList<DerbyGame.Bet> bets,
        string roomLine = null, string waiting = null)
    {
        Clear();
        _ui.Resize();
        var portrait = Portrait;
        var list = portrait ? Box(_ui.Safe, new Vector2(0, 0.46f), new Vector2(1, 1), new Vector2(8, 4), new Vector2(-8, -8))
                            : Box(_ui.Safe, new Vector2(0, 0), new Vector2(0.56f, 1), new Vector2(14, 14), new Vector2(-6, -14));
        Fill(list, Shade);
        var lc = NativeUiSurface.Column(list, portrait ? 8 : 14, portrait ? 3 : 6);
        lc.childForceExpandHeight = false;
        Text(list, $"제{raceNo}경주 · 1600m 모래 · 8두", portrait ? 18 : 22, Color.white, true, TextAnchor.MiddleLeft);
        Text(list, $"보유 {wallet:N0}포인트 · 말을 눌러 고르세요", portrait ? 13 : 15, NativeUiSurface.Muted, false, TextAnchor.MiddleLeft);
        if (roomLine != null) _roomLine = Text(list, roomLine, portrait ? 12 : 15, Gold, true, TextAnchor.MiddleLeft);
        foreach (var h in rows) HorseButton(list, h, h.Number == pick);

        var detail = portrait ? Box(_ui.Safe, new Vector2(0, 0), new Vector2(1, 0.46f), new Vector2(8, 8), new Vector2(-8, -4))
                              : Box(_ui.Safe, new Vector2(0.56f, 0), new Vector2(1, 1), new Vector2(6, 14), new Vector2(-14, -14));
        Fill(detail, Shade);
        var dc = NativeUiSurface.Column(detail, portrait ? 10 : 16, portrait ? 5 : 8);
        dc.childForceExpandHeight = false;
        var small = portrait ? 13 : 15;
        HorseRow sel = null;
        foreach (var h in rows) if (h.Number == pick) sel = h;
        if (sel == null)
        {
            Text(detail, "아직 고른 말이 없습니다", portrait ? 17 : 20, Color.white, true, TextAnchor.MiddleLeft);
            Text(detail, "배당이 높을수록 이길 가능성은 낮지만, 맞히면 많이 받습니다. 패독이 '좋음'인 말은 오늘 컨디션이 좋습니다.", small, NativeUiSurface.Muted, false, TextAnchor.UpperLeft);
        }
        else
        {
            var head = NativeUiSurface.Row(detail, portrait ? 34 : 44);
            head.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            Disc(head, sel.Number, portrait ? 30 : 40, true);
            var nm = Text(head, $"{sel.Name}  <size={small}>배당 {sel.Odds:0.0}배</size>", portrait ? 20 : 24, Color.white, true, TextAnchor.MiddleLeft);
            nm.supportRichText = true;
            nm.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Text(detail, $"{sel.Style} · {sel.Jockey} · 패독 {sel.Paddock}" + (string.IsNullOrEmpty(sel.Prop) ? "" : $" · 소품 {sel.Prop}"), small, NativeUiSurface.Muted, false, TextAnchor.MiddleLeft);
            if (portrait)
            {
                // Narrow screens: the four bars become one line of numbers.
                Text(detail, $"속도 {Score(sel.Speed)} · 지구력 {Score(sel.Stamina)} · 끝발 {Score(sel.Kick)} · 출발 {Score(sel.Break)}", small, Color.white, false, TextAnchor.MiddleLeft);
            }
            else
            {
                Stat(detail, "속도", sel.Speed);
                Stat(detail, "지구력", sel.Stamina);
                Stat(detail, "끝발", sel.Kick);
                Stat(detail, "출발", sel.Break);
            }
            var stakeRow = NativeUiSurface.Row(detail, portrait ? 42 : 52);
            _ui.Button(stakeRow, "−100", () => OnStake?.Invoke(-100));
            Text(stakeRow, $"{stake:N0}P", 22, Gold, true, TextAnchor.MiddleCenter);
            _ui.Button(stakeRow, "+100", () => OnStake?.Invoke(100));
            var win = stake * sel.Odds;
            Text(detail, $"맞히면 약 {Mathf.FloorToInt((float)win):N0}포인트 (최종 배당은 마감 때 정해집니다) · 이번 경주 한도 {budgetLeft:N0}P", portrait ? 12 : 14, NativeUiSurface.Muted, false, TextAnchor.MiddleLeft);
        }
        if (bets.Count > 0)
        {
            var parts = new List<string>();
            foreach (var b in bets) parts.Add($"{b.Name} {b.Number}번 {b.Points:N0}P");
            Text(detail, "예측: " + string.Join(" · ", parts), portrait ? 12 : 14, NativeUiSurface.Muted, false, TextAnchor.MiddleLeft);
        }
        if (waiting != null)
        {
            Text(detail, waiting, portrait ? 15 : 18, Gold, true, TextAnchor.MiddleLeft);
            return;
        }
        var actions = NativeUiSurface.Row(detail, portrait ? 46 : 56);
        _ui.Button(actions, "걸지 않고 보기", () => OnSkip?.Invoke());
        var go = _ui.Button(actions, sel == null ? "말을 고르세요" : $"{sel.Number}번에 걸고 출발", () => OnConfirm?.Invoke(), true);
        go.interactable = sel != null && stake > 0;
    }

    private void HorseButton(Transform parent, HorseRow h, bool selected)
    {
        var r = NativeUiSurface.Rect("Horse" + h.Number, parent);
        var p = Portrait;
        NativeUiSurface.Size(r, p ? 34 : 46);
        var bg = NativeUiSurface.Image(r, selected ? new Color(0.36f, 0.30f, 0.08f, 0.95f) : new Color(0.10f, 0.24f, 0.17f, 0.9f));
        bg.raycastTarget = true;
        var btn = r.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => OnPick?.Invoke(h.Number));
        var row = NativeUiSurface.Rect("Row", r);
        NativeUiSurface.Stretch(row);
        var g = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        g.padding = new RectOffset(8, 12, 4, 4); g.spacing = 10; g.childAlignment = TextAnchor.MiddleLeft;
        g.childControlWidth = true; g.childControlHeight = true; g.childForceExpandWidth = false; g.childForceExpandHeight = false;
        Disc(row, h.Number, p ? 26 : 32, selected);
        var tiny = p ? 11 : 13;
        // "Horse name(bettors)", the same form as the tag over the horse.
        var who = string.IsNullOrEmpty(h.Bettors) ? string.Empty : $"<color=#F2B84B>({h.Bettors})</color>";
        var name = Text(row, $"{h.Name}{who}  <size={tiny}>{h.Style}</size>", p ? 15 : 18, Color.white, true, TextAnchor.MiddleLeft);
        name.horizontalOverflow = HorizontalWrapMode.Overflow;
        name.supportRichText = true;
        name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        var pc = h.Paddock == "좋음" ? new Color(0.45f, 0.9f, 0.55f) : h.Paddock == "나쁨" ? Hot : NativeUiSurface.Muted;
        NativeUiSurface.Size(Text(row, h.Paddock, p ? 12 : 15, pc, true, TextAnchor.MiddleCenter).transform, 26, p ? 36 : 52);
        NativeUiSurface.Size(Text(row, $"{h.Odds:0.0}배", p ? 15 : 18, Gold, true, TextAnchor.MiddleRight).transform, 26, p ? 58 : 76);
    }

    private static int Score(float value) => Mathf.RoundToInt(Mathf.Clamp01(value) * 100f);

    private void Stat(Transform parent, string label, float value)
    {
        var row = NativeUiSurface.Row(parent, 22);
        var g = row.GetComponent<HorizontalLayoutGroup>(); g.childForceExpandWidth = false;
        NativeUiSurface.Size(Text(row, label, 15, NativeUiSurface.Muted, false, TextAnchor.MiddleLeft).transform, 22, 64);
        var track = NativeUiSurface.Rect("Bar", row);
        var le = NativeUiSurface.Size(track, 12); le.flexibleWidth = 1;
        NativeUiSurface.Image(track, new Color(1, 1, 1, 0.12f));
        var fill = NativeUiSurface.Rect("Fill", track);
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
        NativeUiSurface.Image(fill, Gold);
    }

    // ---------- race ----------
    public void ShowRace(int raceNo)
    {
        Clear();
        _ui.Resize();
        var p = Portrait;
        var info = Box(_ui.Safe, new Vector2(0, 1), new Vector2(0, 1), new Vector2(p ? 8 : 12, p ? -62 : -92), new Vector2(p ? 150 : 232, p ? -8 : -12));
        Fill(info, Shade);
        var ic = NativeUiSurface.Column(info, p ? 6 : 10, p ? 0 : 2);
        if (!p) Text(info, $"제{raceNo}경주 1600m", 15, NativeUiSurface.Muted, false, TextAnchor.MiddleLeft);
        _clock = Text(info, "0.0초", p ? 18 : 24, Color.white, true, TextAnchor.MiddleLeft);
        _toGo = Text(info, "", p ? 12 : 15, Gold, true, TextAnchor.MiddleLeft);

        _strip = Box(_ui.Safe, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-190, -58), new Vector2(190, -12));
        var sg = _strip.gameObject.AddComponent<HorizontalLayoutGroup>();
        sg.spacing = 6; sg.childAlignment = TextAnchor.MiddleCenter; sg.childControlWidth = true; sg.childControlHeight = true; sg.childForceExpandWidth = false;
        // On a phone the running order sits just above the commentary box: the top of the view is where the horses run.
        if (p) { sg.spacing = 3; _strip.anchorMin = _strip.anchorMax = new Vector2(0.5f, 0); _strip.offsetMin = new Vector2(-180, 70); _strip.offsetMax = new Vector2(180, 100); }

        var right = Box(_ui.Safe, new Vector2(1, 1), new Vector2(1, 1), new Vector2(p ? -130 : -170, p ? -62 : -120), new Vector2(p ? -8 : -12, p ? -8 : -12));
        var rc = NativeUiSurface.Column(right, 0, 8);
        rc.childForceExpandHeight = false;
        var sb = _ui.Button(right, "2배속", () => OnSpeed?.Invoke());
        _speed = sb.GetComponentInChildren<Text>();
        if (p) { NativeUiSurface.Size(sb.transform, 30); _speed.fontSize = 13; }
        _mine = Text(right, "", p ? 12 : 15, Gold, true, TextAnchor.MiddleRight);

        // Who bet on what, with each horse's live position.
        // On a phone the panel covered the horses; the tags over the horses already say "name(bettors)".
        _bettorPanel = null;
        if (!p)
        {
            _bettorPanel = Box(_ui.Safe, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-210, -300), new Vector2(-12, -128));
            var bc = NativeUiSurface.Column(_bettorPanel, 8, 2);
            bc.childForceExpandHeight = false; bc.childControlHeight = true;
        }

        var feed = Box(_ui.Safe, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-330, p ? 8 : 12), new Vector2(330, p ? 64 : 92));
        Fill(feed, Shade);
        var fc = NativeUiSurface.Column(feed, p ? 6 : 12, p ? 2 : 4);
        fc.childForceExpandHeight = false;
        for (var i = 0; i < 2; i++) _feed.Add(Text(feed, "", i == 0 ? (p ? 15 : 20) : (p ? 12 : 16), i == 0 ? Color.white : NativeUiSurface.Muted, i == 0, TextAnchor.MiddleCenter));

        _caption = Text(_ui.Safe, "", 15, Color.white, false, TextAnchor.MiddleCenter);
        var cr = _caption.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0); cr.offsetMin = new Vector2(-300, p ? 104 : 98); cr.offsetMax = new Vector2(300, p ? 126 : 122);
    }

    public void UpdateRace(float clock, float toGo, IReadOnlyList<int> order, int mine, string speedLabel, IReadOnlyList<DerbyGame.Bet> bets)
    {
        if (_clock == null) return;
        _clock.text = $"{clock:0.0}초";
        _toGo.text = toGo > 0 ? $"남은 거리 {Mathf.CeilToInt(toGo)}m" : "결승";
        _speed.text = speedLabel;
        if (mine > 0)
        {
            var rank = 0;
            for (var i = 0; i < order.Count; i++) if (order[i] == mine) rank = i + 1;
            _mine.text = $"내 말 {mine}번 · {rank}위";
        }
        else _mine.text = "예측 없음";
        NativeUiSurface.Clear(_strip);
        foreach (var n in order) Disc(_strip, n, Portrait ? 26 : 36, n == mine);
        if (_bettorPanel == null) return;
        NativeUiSurface.Clear(_bettorPanel);
        if (bets.Count == 0) return;
        var bg = Fill(_bettorPanel, Shade);
        Text(_bettorPanel, "예측 현황", 14, NativeUiSurface.Muted, false, TextAnchor.MiddleLeft);
        foreach (var b in bets)
        {
            var rank = 0;
            for (var i = 0; i < order.Count; i++) if (order[i] == b.Number) rank = i + 1;
            var row = NativeUiSurface.Row(_bettorPanel, 26);
            var g = row.GetComponent<HorizontalLayoutGroup>(); g.childForceExpandWidth = false; g.spacing = 6;
            var nm = Text(row, b.Name, 15, b.Me ? Gold : Color.white, b.Me, TextAnchor.MiddleLeft);
            nm.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Disc(row, b.Number, 22, b.Me);
            NativeUiSurface.Size(Text(row, $"{rank}위", 15, rank == 1 ? Gold : Color.white, true, TextAnchor.MiddleRight).transform, 22, 40);
        }
    }

    public void Say(string line, bool hot)
    {
        if (_feed.Count < 2) return;
        _feed[1].text = _feed[0].text;
        _feed[0].text = line;
        _feed[0].color = hot ? Gold : Color.white;
    }

    public void SetCaption(string text)
    {
        if (_caption != null) _caption.text = text ?? string.Empty;
    }

    public void ShowCountdown(string text)
    {
        if (_countdown == null)
        {
            _countdown = Text(_ui.Safe, "", 96, Color.white, true, TextAnchor.MiddleCenter);
            NativeUiSurface.Stretch(_countdown.rectTransform);
            _countdown.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
        }
        _countdown.text = text;
        _countdown.transform.SetAsLastSibling();
    }

    public void HideCountdown()
    {
        if (_countdown != null) { UnityEngine.Object.Destroy(_countdown.gameObject); _countdown = null; }
    }

    // ---------- result ----------
    public void ShowResult(int raceNo, IReadOnlyList<(int n, string name, string margin, float time)> order, string photo, string myLine, bool hit, int wallet,
        IReadOnlyList<DerbyGame.Bet> bets, int winner, string roomLine = null, string nextLabel = "다음 경주")
    {
        Clear();
        _ui.Resize();
        var landscape = !Portrait && bets.Count > 0;
        var half = roomLine != null ? 290 : 250;
        var panel = Box(_ui.Safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), landscape ? new Vector2(-470, -half) : new Vector2(-260, -half), landscape ? new Vector2(50, half) : new Vector2(260, half));
        if (Portrait) { panel.anchorMin = new Vector2(0, 0); panel.anchorMax = new Vector2(1, 1); panel.offsetMin = new Vector2(10, 10); panel.offsetMax = new Vector2(-10, -10); }
        Fill(panel, new Color(0.04f, 0.12f, 0.08f, 0.94f));
        var c = NativeUiSurface.Column(panel, 18, 6);
        c.childForceExpandHeight = false;
        Text(panel, $"제{raceNo}경주 결과", 26, Color.white, true, TextAnchor.MiddleLeft);
        if (!string.IsNullOrEmpty(photo)) Text(panel, photo, 16, Hot, true, TextAnchor.MiddleLeft);
        for (var i = 0; i < order.Count; i++)
        {
            var o = order[i];
            var narrow = Portrait;
            var row = NativeUiSurface.Row(panel, narrow ? 28 : 30);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            NativeUiSurface.Size(Text(row, $"{i + 1}착", narrow ? 14 : 16, i == 0 ? Gold : Color.white, true, TextAnchor.MiddleLeft).transform, 26, narrow ? 34 : 44);
            Disc(row, o.n, narrow ? 22 : 26, false);
            var nm = Text(row, o.name, narrow ? 15 : 17, Color.white, i == 0, TextAnchor.MiddleLeft);
            nm.horizontalOverflow = HorizontalWrapMode.Overflow;
            nm.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            NativeUiSurface.Size(Text(row, o.margin, narrow ? 12 : 15, NativeUiSurface.Muted, false, TextAnchor.MiddleRight).transform, 26, narrow ? 58 : 80);
            NativeUiSurface.Size(Text(row, o.time < 0f ? "기록 없음" : $"{o.time:0.00}초", narrow ? 12 : 15, NativeUiSurface.Muted, false, TextAnchor.MiddleRight).transform, 26, narrow ? 56 : 76);
        }
        NativeUiSurface.Size(Text(panel, myLine, Portrait ? 16 : 19, hit ? Gold : Color.white, true, TextAnchor.MiddleLeft).transform, Portrait ? 26 : 30);
        NativeUiSurface.Size(Text(panel, $"보유 포인트 {wallet:N0}", Portrait ? 14 : 16, NativeUiSurface.Muted, false, TextAnchor.MiddleLeft).transform, 22);
        if (roomLine != null) NativeUiSurface.Size((_roomLine = Text(panel, roomLine, Portrait ? 12 : 14, Gold, true, TextAnchor.MiddleLeft)).transform, Portrait ? 50 : 56);
        var actions = NativeUiSurface.Row(panel, 56);
        _ui.Button(actions, nextLabel, () => OnNext?.Invoke(), true);
        if (bets.Count == 0) return;

        // Settlement for everyone who bet: name, horse, stake, payout.
        Transform side = panel;
        if (landscape)
        {
            var box = Box(_ui.Safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(62, -250), new Vector2(470, 250));
            Fill(box, new Color(0.04f, 0.12f, 0.08f, 0.94f));
            var sc = NativeUiSurface.Column(box, 18, 6);
            sc.childForceExpandHeight = false;
            side = box;
        }
        Text(side, "정산", 22, Color.white, true, TextAnchor.MiddleLeft);
        foreach (var b in bets)
        {
            var won = b.Number == winner;
            var row = NativeUiSurface.Row(side, 34);
            var g = row.GetComponent<HorizontalLayoutGroup>(); g.childForceExpandWidth = false; g.spacing = 8;
            var nm = Text(row, b.Name, 17, b.Me ? Gold : Color.white, true, TextAnchor.MiddleLeft);
            nm.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Disc(row, b.Number, 26, won);
            NativeUiSurface.Size(Text(row, $"{b.Points:N0}P", 15, NativeUiSurface.Muted, false, TextAnchor.MiddleRight).transform, 30, 64);
            var got = won ? $"+{b.Payout:N0}P" : $"-{b.Points:N0}P";
            NativeUiSurface.Size(Text(row, got, 17, won ? Gold : Hot, true, TextAnchor.MiddleRight).transform, 30, 92);
        }
    }
}
