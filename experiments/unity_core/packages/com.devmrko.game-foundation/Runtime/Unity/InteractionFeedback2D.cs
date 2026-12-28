#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using GameFoundation.Core;

namespace GameFoundation.Unity
{
    public sealed class FloatingToast2D
    {
        public string Text;
        public Color Color;
        public float Age;
        /// <summary>From the runner, so the words keep up with a racer that moves several metres while they show.</summary>
        public Vector3 Offset;
    }

    /// <summary>
    /// Reusable Observer translating structured GameSession events into burst rings,
    /// floating toasts, and a single status banner without polling or string-matching UI state.
    /// </summary>
    public sealed class InteractionFeedback2D
    {
        private sealed class BurstFx
        {
            public GameObject Obj;
            public SpriteRenderer Sr;
            public float Age, Life, FromSize, ToSize;
            public Vector2 Speed;
            public Color BaseColor;
        }

        private const int PuffsPerHit = 9;

        private readonly Transform _parent;
        private readonly Sprite _ringSprite;
        private readonly Func<string, string> _itemNameResolver;
        private readonly Sprite _puffSprite;
        private readonly List<BurstFx> _bursts = new List<BurstFx>();
        private readonly Stack<BurstFx> _idle = new Stack<BurstFx>();
        private readonly List<FloatingToast2D> _toasts = new List<FloatingToast2D>();

        public string Banner { get; private set; } = string.Empty;
        public IReadOnlyList<FloatingToast2D> Toasts => _toasts;
        public float BannerAge { get; private set; }
        public const float ToastSeconds = 1.1f;

        public InteractionFeedback2D(Transform parent, Sprite ringSprite, Func<string, string> itemNameResolver, Sprite puffSprite = null)
        {
            _puffSprite = puffSprite;
            _parent = parent;
            _ringSprite = ringSprite;
            _itemNameResolver = itemNameResolver ?? (id => id);
        }

        public void SetBanner(string message){message=message??string.Empty;if(message==Banner)return;Banner=message;BannerAge=0f;}

        public void Reset(string initialBanner)
        {
            Banner = initialBanner;
            BannerAge = 0f;
            for (int i = 0; i < _bursts.Count; i++)
            {
                Rest(_bursts[i]);
            }
            _bursts.Clear();
            _toasts.Clear();
        }

        /// <summary>Short words by the runner for what just happened; the banner is only for instructions.</summary>
        public void HandleEvent(GameEvent ev, string localPlayerId, Vector3 playerWorldPos)
        {
            bool isLocal = ev.Payload.TryGetValue("player_id", out var pid) && Equals(pid, localPlayerId);
            if (ev.Type == "race_go")
            {
                SetBanner("출발! 방향키로 달리세요");
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.6f, 0f), new Color(0.52f, 1f, 0.68f));
                return;
            }
            if (ev.Type == "race_finished")
            {
                var winner = Value(ev, "winner");
                SetBanner(winner == "" ? "무승부" : winner == localPlayerId ? "1위" : "상대가 먼저 도착했습니다");
                return;
            }
            if (!isLocal) return;
            var body = playerWorldPos + new Vector3(0f, 0.9f, 0f);
            var item = Value(ev, "item_id");
            switch (ev.Type)
            {
                case "pickup_accepted": SpawnBurst(body, new Color(1f, 0.88f, 0.45f)); break;
                case "pickup_opened": SpawnBurst(body, new Color(0.45f, 0.96f, 0.76f)); break;
                case "pickup_rejected":
                    var reason = Value(ev, "reason");
                    var message = Value(ev, "safe_message");
                    // A full slot is common and its full explanation is longer than a phone is wide.
                    if (reason == PickupRejectionReason.SlotOccupied) AddToast("아이템 칸이 찼습니다", new Color(1f, 0.78f, 0.68f));
                    else SetBanner(message != "" ? message : PickupErrors.TryResolve(reason, out var desc) ? desc.SafeMessage : reason);
                    break;
                case "item_consumed":
                    SpawnBurst(body, new Color(0.76f, 0.62f, 0.98f));
                    if (item != "") AddToast(_itemNameResolver(item) + " 사용", new Color(0.90f, 0.84f, 1f));
                    break;
                case "ability_used":
                    var ability = Value(ev, "ability");
                    var c = ability == "stout" ? new Color(0.38f, 0.85f, 1f) : ability == "frost" ? new Color(0.68f, 0.92f, 1f) : new Color(0.45f, 0.95f, 0.86f);
                    SpawnBurst(body, c);
                    AddToast(ability == "stretch" ? "다리 늘이기" : ability == "stout" ? "물 뿜기" : ability == "frost" ? "물 얼리기" : "귀 기울이기", c, ability == "stretch" ? 1.5f : 0f);
                    break;
                case "water_collected":
                    SpawnBurst(body, new Color(0.42f, 0.84f, 0.98f));
                    AddToast("물 저장", new Color(0.62f, 0.92f, 1f));
                    break;
                case "trap_blocked":
                    SpawnBurst(body, new Color(0.55f, 0.95f, 1f));
                    Scatter(body, new Color(0.70f, 0.97f, 1f), 14, 2f * Mathf.PI, 1.1f);
                    AddToast("보호막이 막음", new Color(0.62f, 0.95f, 1f));
                    break;
                case "trap_evaded": AddToast("피함", new Color(0.86f, 0.76f, 1f)); break;
                case "trap_hit":
                    SpawnBurst(body, new Color(0.98f, 0.38f, 0.48f));
                    Puffs(body, new Color(1f, 0.80f, 0.62f), PuffsPerHit);
                    AddToast(_itemNameResolver(item) + "에 맞음", new Color(1f, 0.62f, 0.62f));
                    break;
                case "terrain_hit":
                    Puffs(playerWorldPos + new Vector3(0f, 0.25f, 0f), new Color(0.93f, 0.82f, 0.62f), PuffsPerHit);
                    SpawnBurst(body, new Color(1f, 0.72f, 0.36f));
                    AddToast("부딪힘", new Color(1f, 0.82f, 0.50f));
                    break;
                case "boost_pad_triggered":
                    SpawnBurst(body, new Color(1f, 0.88f, 0.32f));
                    Puffs(playerWorldPos, new Color(1f, 0.92f, 0.66f), 5);
                    AddToast("가속", new Color(1f, 0.90f, 0.38f));
                    break;
                case "slow_zone_hit": AddToast("감속", new Color(0.95f, 0.78f, 0.62f)); break;
                case "slipstream_triggered":
                    SpawnBurst(body, new Color(0.38f, 0.96f, 1f));
                    AddToast("추격 가속", new Color(0.55f, 0.98f, 1f));
                    break;
            }
        }

        private static string Value(GameEvent ev, string key) => ev.Payload.TryGetValue(key, out var v) ? v?.ToString() ?? "" : "";

        public void Tick(float dt)
        {
            BannerAge += dt;
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                b.Age += dt;
                if (b.Age >= b.Life)
                {
                    Rest(b);
                    _bursts.RemoveAt(i);
                    continue;
                }
                float t = b.Age / b.Life;
                float eased = 1f - (1f - t) * (1f - t);
                float s = Mathf.Lerp(b.FromSize, b.ToSize, eased);
                b.Obj.transform.position += (Vector3)(b.Speed * ((1f - t) * dt));
                b.Obj.transform.localScale = new Vector3(s, s, 1f);
                b.Sr.color = new Color(b.BaseColor.r, b.BaseColor.g, b.BaseColor.b, 1f - t);
            }
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                _toasts[i].Age += dt;
                _toasts[i].Offset += new Vector3(0f, dt * 0.6f, 0f);
                if (_toasts[i].Age >= ToastSeconds) _toasts.RemoveAt(i);
            }
        }

        private void SpawnBurst(Vector3 pos, Color color)
        {
            Show(_ringSprite, pos, color, 0.45f, 0.45f, 2.6f, Vector2.zero, 18);
        }

        /// <summary>Dust thrown out to both sides of the feet.</summary>
        private void Puffs(Vector3 pos, Color color, int count) => Scatter(pos, color, count, Mathf.PI, 0f);

        private void Scatter(Vector3 pos, Color color, int count, float arc, float distance)
        {
            if (_puffSprite == null) return;
            for (int i = 0; i < count; i++)
            {
                float angle = arc * (i + UnityEngine.Random.value) / count, speed = UnityEngine.Random.Range(2.2f, 4.6f);
                Show(_puffSprite, pos + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * distance, color, UnityEngine.Random.Range(0.32f, 0.55f), UnityEngine.Random.Range(0.22f, 0.42f), 0.08f,
                    new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed * 0.7f), 17);
            }
        }

        private void Show(Sprite sprite, Vector3 pos, Color color, float life, float fromSize, float toSize, Vector2 speed, int order)
        {
            BurstFx b;
            if (_idle.Count > 0) b = _idle.Pop();
            else
            {
                var go = new GameObject("BurstFx");
                go.transform.SetParent(_parent, false);
                b = new BurstFx { Obj = go, Sr = go.AddComponent<SpriteRenderer>() };
            }
            b.Age = 0f; b.Life = life; b.FromSize = fromSize; b.ToSize = toSize; b.Speed = speed; b.BaseColor = color;
            b.Obj.transform.position = pos;
            b.Obj.transform.localScale = new Vector3(fromSize, fromSize, 1f);
            b.Sr.sprite = sprite; b.Sr.color = color; b.Sr.sortingOrder = order;
            b.Obj.SetActive(true);
            _bursts.Add(b);
        }

        private void Rest(BurstFx b)
        {
            b.Obj.SetActive(false);
            _idle.Push(b);
        }

        private void AddToast(string text, Color color, float higher = 0f)
        {
            for (int i = 0; i < _toasts.Count; i++) _toasts[i].Offset += new Vector3(0f, 0.62f, 0f);
            _toasts.Add(new FloatingToast2D { Offset = new Vector3(0f, 2.9f + higher, 0f), Text = text, Color = color });
        }
    }
}
#endif
