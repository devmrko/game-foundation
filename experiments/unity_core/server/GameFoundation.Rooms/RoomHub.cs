using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GameFoundation.Core;

namespace GameFoundation.Rooms
{
    /// <summary>
    /// WebSocket host for any IRoomGame. Client → host JSON: create{name}, join{code,name}, leave, and game messages
    /// (passed to IRoomGame.Command). Host → client: welcome{code,name}, error{message}, left, and the game's state.
    /// All rooms are touched under one lock; each connection has one sender.
    /// </summary>
    public sealed class RoomHub
    {
        public sealed class Options
        {
            public int MaxRooms = 200;
            public int MaxMessageBytes = 4096;
            public int CodeLength = 4;
            public string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            public int NameLength = 8;
            /// <summary>How often rooms move on. Real-time games need less than their step.</summary>
            public double PumpSeconds = 0.2;
            /// <summary>A person who takes no data for this long is disconnected, so nobody else has to wait.</summary>
            public double SendTimeoutSeconds = 10.0;
            /// <summary>Wrong codes and new rooms one connection may use before it is closed or refused.</summary>
            public int MaxFailedJoins = 10, MaxCreates = 10;
            /// <summary>Close a line in a room that has sent nothing for this long; 0 never does. Only for clients that send
            /// "ping" by themselves (web/rooms/room-client.mjs): a phone that lost power does not say goodbye.</summary>
            public double SilentSeconds = 0;
            /// <summary>Resend the state this often even without changes, so clocks on screen stay right.</summary>
            public double HeartbeatSeconds = 1.0;
        }

        /// <summary>Makes a room: code, current time, a random seed.</summary>
        public delegate IRoomGame RoomFactory(string code, double now, int seed);

        private sealed class Connection
        {
            public WebSocket Socket;
            public IRoomGame Room;
            public string Name;
            public int SentVersion = -1;
            public int FailedJoins, Creates;
            public double SentAt, HeardAt;
            public readonly SemaphoreSlim Sending = new SemaphoreSlim(1, 1);
        }

        private readonly RoomFactory _factory;
        private readonly Options _options;
        private readonly object _gate = new object();
        private readonly Dictionary<string, IRoomGame> _rooms = new Dictionary<string, IRoomGame>();
        private readonly List<Connection> _connections = new List<Connection>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Random _random = new Random();

        public RoomHub(RoomFactory factory, Options options = null)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _options = options ?? new Options();
        }

        private double Now => _clock.Elapsed.TotalSeconds;

        public int RoomCount { get { lock (_gate) return _rooms.Count; } }
        public int ConnectionCount { get { lock (_gate) return _connections.Count; } }

        /// <summary>Runs one accepted socket until it closes.</summary>
        public async Task Serve(WebSocket socket, CancellationToken token)
        {
            var c = new Connection { Socket = socket, HeardAt = Now };
            lock (_gate) _connections.Add(c);
            var buffer = new byte[_options.MaxMessageBytes];
            try
            {
                while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    var count = 0;
                    WebSocketReceiveResult r;
                    do
                    {
                        r = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, count, buffer.Length - count), token);
                        if (r.MessageType == WebSocketMessageType.Close) return;
                        count += r.Count;
                    } while (!r.EndOfMessage && count < buffer.Length);
                    if (!r.EndOfMessage || r.MessageType != WebSocketMessageType.Text) return; // too big or binary: drop the connection
                    lock (_gate) c.HeardAt = Now;
                    await Handle(c, Encoding.UTF8.GetString(buffer, 0, count));
                }
            }
            catch (Exception e) when (e is WebSocketException || e is OperationCanceledException) { }
            finally
            {
                lock (_gate)
                {
                    _connections.Remove(c);
                    c.Room?.Leave(c.Name, Now);
                }
            }
        }

        private async Task Handle(Connection c, string text)
        {
            Dictionary<string, object> fields;
            try { fields = Flatten(JsonDocument.Parse(text).RootElement); }
            catch (Exception e) when (e is JsonException || e is InvalidOperationException) { await Send(c, Error("요청 형식이 올바르지 않습니다.")); return; }
            var type = fields.TryGetValue("type", out var t) ? t as string ?? string.Empty : string.Empty;
            if (type == "ping") return;
            Dictionary<string, object> reply = null;
            lock (_gate)
            {
                var now = Now;
                switch (type)
                {
                    case "create":
                    case "join":
                        reply = Enter(c, type, fields, now);
                        break;
                    case "leave":
                        c.Room?.Leave(c.Name, now);
                        c.Room = null;
                        reply = new Dictionary<string, object> { ["type"] = "left" };
                        break;
                    default:
                        if (c.Room == null) { reply = Error("방에 들어와 있지 않습니다."); break; }
                        var error = c.Room.Command(c.Name, type, fields, now);
                        if (!string.IsNullOrEmpty(error)) reply = Error(error);
                        break;
                }
            }
            if (reply != null) await Send(c, reply);
            if (c.FailedJoins >= _options.MaxFailedJoins) c.Socket.Abort(); // guessing codes
            Push();
        }

        private Dictionary<string, object> Enter(Connection c, string type, Dictionary<string, object> fields, double now)
        {
            if (c.Room != null) return Error("이미 방에 들어와 있습니다.");
            IRoomGame room;
            if (type == "create")
            {
                if (++c.Creates > _options.MaxCreates || _rooms.Count >= _options.MaxRooms) return Error("지금은 방을 더 만들 수 없습니다. 잠시 뒤 다시 시도해 주세요.");
                room = _factory(NewCode(), now, _random.Next());
                _rooms[room.Code] = room;
            }
            else
            {
                var code = (fields.TryGetValue("code", out var v) ? v as string ?? string.Empty : string.Empty).Trim().ToUpperInvariant();
                if (!_rooms.TryGetValue(code, out room)) { c.FailedJoins++; return Error("방 코드를 찾지 못했습니다."); }
            }
            var name = RoomNames.Clean(fields.TryGetValue("name", out var n) ? n as string : null, _options.NameLength);
            var error = room.Join(name, now);
            if (!string.IsNullOrEmpty(error)) return Error(error);
            c.Room = room;
            c.Name = name;
            c.SentVersion = -1;
            return new Dictionary<string, object> { ["type"] = "welcome", ["code"] = room.Code, ["name"] = name };
        }

        /// <summary>Call a few times a second: moves every room on, removes idle rooms and sends changed states.</summary>
        public void Pump()
        {
            var silent = new List<Connection>();
            lock (_gate)
            {
                var now = Now;
                if (_options.SilentSeconds > 0) silent = _connections.FindAll(c => c.Room != null && now - c.HeardAt > _options.SilentSeconds);
                var gone = new List<string>();
                foreach (var kv in _rooms)
                {
                    try
                    {
                        kv.Value.Tick(now);
                        if (kv.Value.Idle(now)) gone.Add(kv.Key);
                    }
                    catch (Exception e) // one broken room must not stop the others
                    {
                        Console.Error.WriteLine($"room {kv.Key} removed: {e}");
                        gone.Add(kv.Key);
                    }
                }
                foreach (var code in gone) _rooms.Remove(code);
            }
            foreach (var c in silent) c.Socket.Abort(); // Serve then takes the person out of the room
            Push();
        }

        public double PumpSeconds => _options.PumpSeconds;

        // States are not awaited: one slow phone must not hold up the other rooms. It skips to the newest state instead.
        private void Push()
        {
            var outgoing = new List<(Connection, Dictionary<string, object>)>();
            lock (_gate)
            {
                var now = Now;
                foreach (var c in _connections)
                {
                    if (c.Room == null || c.Sending.CurrentCount == 0) continue;
                    if (c.SentVersion == c.Room.Version && now - c.SentAt < _options.HeartbeatSeconds) continue;
                    c.SentVersion = c.Room.Version;
                    c.SentAt = now;
                    outgoing.Add((c, c.Room.State(c.Name, now)));
                }
            }
            foreach (var (c, state) in outgoing) _ = Send(c, state);
        }

        private async Task Send(Connection c, Dictionary<string, object> message)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(message);
            await c.Sending.WaitAsync();
            try
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(_options.SendTimeoutSeconds));
                if (c.Socket.State == WebSocketState.Open)
                    await c.Socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, limit.Token);
            }
            catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is ObjectDisposedException || e is InvalidOperationException) { }
            finally { c.Sending.Release(); }
        }

        private string NewCode()
        {
            while (true)
            {
                var chars = new char[_options.CodeLength];
                for (var i = 0; i < chars.Length; i++) chars[i] = _options.CodeLetters[_random.Next(_options.CodeLetters.Length)];
                var code = new string(chars);
                if (!_rooms.ContainsKey(code)) return code;
            }
        }

        /// <summary>Top-level fields of a JSON object as strings, longs, doubles and booleans (nested values are dropped).</summary>
        public static Dictionary<string, object> Flatten(JsonElement m)
        {
            var d = new Dictionary<string, object>();
            if (m.ValueKind != JsonValueKind.Object) return d;
            foreach (var p in m.EnumerateObject())
            {
                switch (p.Value.ValueKind)
                {
                    case JsonValueKind.String: d[p.Name] = p.Value.GetString(); break;
                    case JsonValueKind.Number: d[p.Name] = p.Value.TryGetInt64(out var l) ? l : (object)p.Value.GetDouble(); break;
                    case JsonValueKind.True: d[p.Name] = true; break;
                    case JsonValueKind.False: d[p.Name] = false; break;
                }
            }
            return d;
        }

        private static Dictionary<string, object> Error(string message) => new Dictionary<string, object> { ["type"] = "error", ["message"] = message };
    }
}
