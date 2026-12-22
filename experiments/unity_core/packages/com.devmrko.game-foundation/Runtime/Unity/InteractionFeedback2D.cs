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
        public Vector3 WorldPos;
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
            public float Age;
            public Color BaseColor;
        }

        private readonly Transform _parent;
        private readonly Sprite _ringSprite;
        private readonly Func<string, string> _itemNameResolver;
        private readonly List<BurstFx> _bursts = new List<BurstFx>();
        private readonly List<FloatingToast2D> _toasts = new List<FloatingToast2D>();

        public string Banner { get; private set; } = string.Empty;
        public IReadOnlyList<FloatingToast2D> Toasts => _toasts;
        public Action<float, float> OnCameraShake;

        public InteractionFeedback2D(Transform parent, Sprite ringSprite, Func<string, string> itemNameResolver)
        {
            _parent = parent;
            _ringSprite = ringSprite;
            _itemNameResolver = itemNameResolver ?? (id => id);
        }

        public void SetBanner(string message){Banner=message??string.Empty;}

        public void Reset(string initialBanner)
        {
            Banner = initialBanner;
            for (int i = 0; i < _bursts.Count; i++)
            {
                if (_bursts[i].Obj != null) UnityEngine.Object.Destroy(_bursts[i].Obj);
            }
            _bursts.Clear();
            _toasts.Clear();
        }

        public void HandleEvent(GameEvent ev, string localPlayerId, Vector3 playerWorldPos)
        {
            bool isLocal = ev.Payload.TryGetValue("player_id", out var pid) && Equals(pid, localPlayerId);

            if (ev.Type == "pickup_accepted" && isLocal)
            {
                Banner = "상자 개봉 중…";
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.7f, 0f), new Color(1f, 0.88f, 0.45f));
                AddToast(playerWorldPos + new Vector3(0f, 1.5f, 0f), "상자 개봉 중…", new Color(1f, 0.90f, 0.50f));
            }
            else if (ev.Type == "pickup_rejected" && isLocal)
            {
                var reason = ev.Payload.TryGetValue("reason", out var r) ? r?.ToString() : "unknown";
                var safeMessage = ev.Payload.TryGetValue("safe_message", out var msg)
                    ? msg?.ToString()
                    : (PickupErrors.TryResolve(reason, out var desc) ? desc.SafeMessage : reason);
                Banner = safeMessage;
                AddToast(playerWorldPos + new Vector3(0f, 1.5f, 0f), safeMessage, new Color(1f, 0.56f, 0.48f));
            }
            else if (ev.Type == "pickup_opened" && isLocal)
            {
                var item = ev.Payload.TryGetValue("item_id", out var id) ? id?.ToString() : "";
                var display = _itemNameResolver(item);
                Banner = $"{display} 획득";
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.8f, 0f), new Color(0.45f, 0.96f, 0.76f));
                AddToast(playerWorldPos + new Vector3(0f, 1.7f, 0f), "+ " + display, new Color(0.48f, 0.98f, 0.78f));
            }
            else if (ev.Type == "item_consumed" && isLocal)
            {
                var item = ev.Payload.TryGetValue("item_id", out var id) ? id?.ToString() : "";
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.7f, 0f), new Color(0.76f, 0.62f, 0.98f));
                AddToast(playerWorldPos + new Vector3(0f, 1.6f, 0f), _itemNameResolver(item) + " 사용!", new Color(0.86f, 0.76f, 1f));
            }
            else if (ev.Type == "ability_used" && isLocal)
            {
                var ab = ev.Payload.TryGetValue("ability", out var a) ? a?.ToString() : "";
                Color c = ab == "stout" ? new Color(0.38f, 0.85f, 1f) : (ab == "frost" ? new Color(0.68f, 0.92f, 1f) : new Color(0.32f, 0.92f, 0.84f));
                string label = ab == "stretch" ? "다리 늘이기 · 함정 넘기!" : (ab == "stout" ? "물 분사 가속!" : (ab == "frost" ? "온도 강화 · 둔화 해제!" : "청각 집중!"));
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.8f, 0f), c);
                AddToast(playerWorldPos + new Vector3(0f, 2.0f, 0f), label, c);
            }
            else if (ev.Type == "water_collected" && isLocal)
            {
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.6f, 0f), new Color(0.42f, 0.84f, 0.98f));
                AddToast(playerWorldPos + new Vector3(0f, 1.5f, 0f), "물 저장! (Z 분사)", new Color(0.55f, 0.90f, 1f));
            }
            else if (ev.Type == "trap_blocked" && isLocal)
            {
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.7f, 0f), new Color(0.48f, 0.98f, 0.84f));
                AddToast(playerWorldPos + new Vector3(0f, 1.6f, 0f), "보호막 방어!", new Color(0.48f, 0.98f, 0.84f));
            }
            else if (ev.Type == "trap_hit" && isLocal)
            {
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.7f, 0f), new Color(0.98f, 0.38f, 0.48f));
                AddToast(playerWorldPos + new Vector3(0f, 1.6f, 0f), "함정 피격! (잠시 무적)", new Color(1f, 0.45f, 0.52f));
                OnCameraShake?.Invoke(0.28f, 0.24f);
            }
            else if (ev.Type == "boost_pad_triggered" && isLocal)
            {
                Banner = "[부스트 패드] 순간 가속!";
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.5f, 0f), new Color(1f, 0.88f, 0.32f));
                AddToast(playerWorldPos + new Vector3(0f, 1.7f, 0f), "부스트 패드!", new Color(1f, 0.90f, 0.38f));
                OnCameraShake?.Invoke(0.10f, 0.14f);
            }
            else if (ev.Type == "slow_zone_hit" && isLocal)
            {
                Banner = "[둔화 구간] 속도가 떨어졌습니다!";
                AddToast(playerWorldPos + new Vector3(0f, 1.5f, 0f), "둔화 구간!", new Color(0.86f, 0.62f, 0.44f));
                OnCameraShake?.Invoke(0.18f, 0.18f);
            }
            else if (ev.Type == "slipstream_triggered" && isLocal)
            {
                Banner = "[슬립스트림] 추격 가속 발동!";
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.7f, 0f), new Color(0.38f, 0.96f, 1f));
                AddToast(playerWorldPos + new Vector3(0f, 1.8f, 0f), "슬립스트림 가속!", new Color(0.45f, 0.98f, 1f));
                OnCameraShake?.Invoke(0.08f, 0.12f);
            }
            else if (ev.Type == "race_go")
            {
                Banner = "출발! 방향키로 질주하세요!";
                SpawnBurst(playerWorldPos + new Vector3(0f, 0.6f, 0f), new Color(0.52f, 1f, 0.68f));
            }
            else if (ev.Type == "race_finished")
            {
                var winner = ev.Payload.TryGetValue("winner", out var w) ? w?.ToString() : "";
                Banner = string.IsNullOrEmpty(winner) ? "무승부" : (winner == localPlayerId ? "1위 승리" : "상대가 먼저 도착했습니다");
            }
        }

        public void Tick(float dt)
        {
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                b.Age += dt;
                if (b.Age >= 0.45f)
                {
                    if (b.Obj != null) UnityEngine.Object.Destroy(b.Obj);
                    _bursts.RemoveAt(i);
                    continue;
                }
                float t = b.Age / 0.45f;
                float s = Mathf.Lerp(0.45f, 2.6f, t);
                b.Obj.transform.localScale = new Vector3(s, s, 1f);
                b.Sr.color = new Color(b.BaseColor.r, b.BaseColor.g, b.BaseColor.b, 1f - t);
            }
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                _toasts[i].Age += dt;
                _toasts[i].WorldPos += new Vector3(0f, dt * 1.1f, 0f);
                if (_toasts[i].Age >= 1.15f) _toasts.RemoveAt(i);
            }
        }

        private void SpawnBurst(Vector3 pos, Color color)
        {
            var go = new GameObject("BurstFx");
            go.transform.SetParent(_parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.4f, 0.4f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _ringSprite;
            sr.color = color;
            sr.sortingOrder = 18;
            _bursts.Add(new BurstFx { Obj = go, Sr = sr, Age = 0f, BaseColor = color });
        }

        private void AddToast(Vector3 worldPos, string text, Color color)
        {
            _toasts.Add(new FloatingToast2D { WorldPos = worldPos, Text = text, Color = color, Age = 0f });
        }
    }
}
#endif
