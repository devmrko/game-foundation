using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Client side of a named-room host (see IRoomGame): create or join a room by code with a display name, then
    /// receive the room's states. Transport- and engine-free: the game wires Outbound to its socket and calls
    /// Opened/Closed/Receive from the socket's events.
    /// Messages: → create{name}, join{code,name}, leave, game messages; ← welcome{code,name}, error{message}, state{...}, left.
    /// </summary>
    public sealed class NamedRoomClient
    {
        /// <summary>Sends one JSON object to the host.</summary>
        public Action<Dictionary<string, object>> Outbound;
        /// <summary>Called for every state of the joined room.</summary>
        public Action<Dictionary<string, object>> StateReceived;
        /// <summary>Called when joining failed or the connection was lost; Message says why.</summary>
        public Action Failed;
        public Action Joined;

        public string Code { get; private set; } = string.Empty;
        public string Name { get; private set; } = string.Empty;
        public string Message { get; private set; } = string.Empty;
        public bool InRoom => Code.Length > 0;
        public bool Connecting { get; private set; }

        private string _operation, _wantCode, _wantName;

        /// <summary>Remembers what to do once the socket opens. operation is "create" or "join".</summary>
        public void Begin(string operation, string code, string name)
        {
            if (operation != "create" && operation != "join") throw new ArgumentException("Unknown room operation");
            _operation = operation;
            _wantCode = (code ?? string.Empty).Trim().ToUpperInvariant();
            _wantName = RoomNames.Clean(name);
            Connecting = true;
            Message = "연결 중…";
        }

        public void Opened()
        {
            if (_operation == "create") Send(new Dictionary<string, object> { ["type"] = "create", ["name"] = _wantName });
            else Send(new Dictionary<string, object> { ["type"] = "join", ["code"] = _wantCode, ["name"] = _wantName });
        }

        public void Closed()
        {
            var was = InRoom;
            Code = string.Empty;
            Connecting = false;
            Message = was ? "서버 연결이 끊겼습니다. 방 코드로 다시 들어와 주세요." : "서버에 연결하지 못했습니다. 잠시 뒤 다시 시도해 주세요.";
            Failed?.Invoke();
        }

        /// <summary>Returns an error text to show inside the room (or "" when nothing to show).</summary>
        public string Receive(Dictionary<string, object> m)
        {
            switch (Text(m, "type"))
            {
                case "welcome":
                    Code = Text(m, "code");
                    Name = Text(m, "name");
                    Connecting = false;
                    Message = string.Empty;
                    Joined?.Invoke();
                    return string.Empty;
                case "error":
                    if (InRoom) return Text(m, "message");
                    Connecting = false;
                    Message = Text(m, "message");
                    Failed?.Invoke();
                    return string.Empty;
                case "left":
                    Code = string.Empty;
                    return string.Empty;
                case "state":
                    if (InRoom && Text(m, "code") == Code) StateReceived?.Invoke(m);
                    return string.Empty;
                default:
                    return string.Empty;
            }
        }

        /// <summary>Sends a game message (only while in a room).</summary>
        public void Send(string type, params (string key, object value)[] fields)
        {
            if (!InRoom) return;
            var m = new Dictionary<string, object> { ["type"] = type };
            foreach (var (key, value) in fields) m[key] = value;
            Send(m);
        }

        private void Send(Dictionary<string, object> m) => Outbound?.Invoke(m);

        public static string Text(Dictionary<string, object> m, string key) =>
            m != null && m.TryGetValue(key, out var v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
    }
}
