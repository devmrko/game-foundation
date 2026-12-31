#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.Net.WebSockets;
#endif
namespace GameFoundation.Unity
{
    // Raw transport adapter. Room rules and racer simulation never run here.
    public sealed class JsonRoomTransport : MonoBehaviour
    {
        public Action Opened,
            Closed;
        public Action<Dictionary<string, object>> Message,
            Stored;
        private readonly ConcurrentQueue<string> _incoming = new ConcurrentQueue<string>();
        private volatile int _generation;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void GFRoomConnect(string name, string path);

        [DllImport("__Internal")]
        private static extern void GFRoomSend(string name, string value);

        [DllImport("__Internal")]
        private static extern void GFRoomClose(string name);

        [DllImport("__Internal")]
        private static extern void GFRoomStore(string value);

        [DllImport("__Internal")]
        private static extern void GFRoomRead(string name);

        [DllImport("__Internal")]
        private static extern int GFRoomOnlineStart();
#else
        private ClientWebSocket _socket;
        private CancellationTokenSource _cancel;
        private readonly SemaphoreSlim _sending = new SemaphoreSlim(1, 1);
#endif
        public bool OnlineStartRequested
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return GFRoomOnlineStart() != 0;
#else
                return false;
#endif
            }
        }

        public void LoadStored()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GFRoomRead(gameObject.name);
#endif
        }

        public void SaveStored(string code, string token)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GFRoomStore(JsonConvert.SerializeObject(new { code, token }));
#endif
        }

        public void Connect(string path, string desktopOrigin)
        {
            Stop();
#if UNITY_WEBGL && !UNITY_EDITOR
            GFRoomConnect(gameObject.name, path);
#else
            _cancel = new CancellationTokenSource();
            _cancel.CancelAfter(TimeSpan.FromSeconds(12));
            _socket = new ClientWebSocket();
            var uri = new Uri(new Uri(desktopOrigin), path);
            var socketUri = new UriBuilder(uri)
            {
                Scheme = uri.Scheme == "https" ? "wss" : "ws",
                Port = uri.IsDefaultPort ? -1 : uri.Port,
            }.Uri;
            _ = ReceiveLoop(_socket, socketUri, _generation, _cancel.Token);
#endif
        }

        public void Send(Dictionary<string, object> value)
        {
            string text = JsonConvert.SerializeObject(value);
#if UNITY_WEBGL && !UNITY_EDITOR
            GFRoomSend(gameObject.name, text);
#else
            if (_socket != null && _socket.State == WebSocketState.Open)
                _ = SendAsync(_socket, text, _generation);
#endif
        }

        public void Stop()
        {
            _generation++;
#if UNITY_WEBGL && !UNITY_EDITOR
            GFRoomClose(gameObject.name);
#else
            _cancel?.Cancel();
            _cancel?.Dispose();
            _cancel = null;
            _socket?.Dispose();
            _socket = null;
#endif
            while (_incoming.TryDequeue(out _)) { }
        }

        public void ReceiveRoomText(string value)
        {
            if (value.Length <= 262144 && _incoming.Count < 256)
                _incoming.Enqueue(value);
        }

        public void ReceiveRoomOpen(string unused)
        {
            _incoming.Enqueue("@open");
        }

        public void ReceiveRoomClosed(string unused)
        {
            _incoming.Enqueue("@closed");
        }

        public void ReceiveRoomStored(string value)
        {
            try
            {
                Stored?.Invoke(Parse(value));
            }
            catch (JsonException)
            { /* Ignore invalid local credentials, never log them. */
            }
        }

        private void Update()
        {
            int count = 0;
            while (count++ < 100 && _incoming.TryDequeue(out string text))
            {
                if (text == "@open")
                {
                    Opened?.Invoke();
                    continue;
                }
                if (text == "@closed")
                {
                    Closed?.Invoke();
                    continue;
                }
                try
                {
                    Message?.Invoke(Parse(text));
                }
                catch (JsonException)
                {
                    Debug.LogWarning("방 응답 형식을 확인하지 못했습니다.");
                }
            }
        }

        public static Dictionary<string, object> Parse(string value) =>
            ConvertToken(JObject.Parse(value)) as Dictionary<string, object>;

        private static object ConvertToken(JToken t)
        {
            if (t is JObject obj)
            {
                var d = new Dictionary<string, object>();
                foreach (var p in obj.Properties())
                    d[p.Name] = ConvertToken(p.Value);
                return d;
            }
            if (t is JArray array)
            {
                var list = new List<object>();
                foreach (var v in array)
                    list.Add(ConvertToken(v));
                return list;
            }
            return (t as JValue)?.Value;
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private async Task ReceiveLoop(ClientWebSocket socket, Uri uri, int generation, CancellationToken token)
        {
            try
            {
                await socket.ConnectAsync(uri, token).ConfigureAwait(false);
                if (generation != _generation)
                    return;
                // Connection timeout only covers opening. The owned cancellation source remains usable.
                _cancel?.CancelAfter(Timeout.Infinite);
                _incoming.Enqueue("@open");
                var buffer = new byte[16384];
                var text = new StringBuilder();
                while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    var chunk = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                    if (chunk.MessageType == WebSocketMessageType.Close)
                        break;
                    if (generation != _generation)
                        return;
                    // Protocol messages are UTF-8 text; decode only after collecting a complete frame.
                    if (chunk.MessageType != WebSocketMessageType.Text)
                        break;
                    for (int i = 0; i < chunk.Count; i++)
                        text.Append((char)buffer[i]);
                    if (text.Length > 262144)
                        break;
                    if (chunk.EndOfMessage)
                    {
                        var bytes = new byte[text.Length];
                        for (int i = 0; i < bytes.Length; i++)
                            bytes[i] = (byte)text[i];
                        ReceiveRoomText(Encoding.UTF8.GetString(bytes));
                        text.Clear();
                    }
                }
            }
            catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is ObjectDisposedException)
            { }
            finally
            {
                if (generation == _generation)
                    _incoming.Enqueue("@closed");
            }
        }

        private async Task SendAsync(ClientWebSocket socket, string text, int generation)
        {
            await _sending.WaitAsync().ConfigureAwait(false);
            try
            {
                if (generation == _generation && socket.State == WebSocketState.Open)
                {
                    var bytes = Encoding.UTF8.GetBytes(text);
                    await socket
                        .SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None)
                        .ConfigureAwait(false);
                }
            }
            catch (Exception e) when (e is WebSocketException || e is ObjectDisposedException)
            {
                if (generation == _generation)
                    _incoming.Enqueue("@closed");
            }
            finally
            {
                _sending.Release();
            }
        }
#endif

        private void OnDestroy()
        {
            Stop();
        }
    }
}
#endif
