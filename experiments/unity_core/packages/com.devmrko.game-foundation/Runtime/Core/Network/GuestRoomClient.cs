using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Transport- and JSON-independent client of a two-seat RoomHub room ("black" and "white") whose people have no names.
    /// The secret name made here and sent on join doubles as the credential for returning to the seat, so the room must
    /// never send it to the other person. For rooms with display names use NamedRoomClient.
    /// </summary>
    public sealed class GuestRoomClient
    {
        public Action<Dictionary<string, object>> Outbound;
        public Action CredentialsChanged;
        public string Code { get; private set; } = "";
        public string Seat { get; private set; } = "";
        public string Token { get; private set; } = "";
        public string Phase { get; private set; } = "lobby";
        public string Message { get; private set; } = "";
        public string SelectedCharacter { get; private set; } = "";
        public bool Connected { get; private set; }
        public bool Busy { get; private set; }
        public bool ResumeRejected { get; private set; }
        public bool Leaving { get; private set; }
        public long Sequence { get; private set; } = -1;
        public long Heartbeats { get; private set; }
        public int Round { get; private set; }
        public Dictionary<string, object> Frame { get; private set; }
        public bool HasRoom => Code != "" && Token != "";
        private readonly string _contentVersion;
        private string _operation = "",
            _joinCode = "",
            _secret = "";
        private float _wait;

        /// <summary>contentVersion marks what this page builds from a seed; the room refuses another one with RoomNames.HasVersion.</summary>
        public GuestRoomClient(string contentVersion = "")
        {
            _contentVersion = contentVersion ?? "";
        }

        public void Restore(string code, string token)
        {
            if (!Connected && !Busy && !string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(token) && token.Length <= 128)
            {
                Code = code;
                Token = token;
            }
        }

        public void Begin(string operation, string character, string code = "")
        {
            if (operation != "create" && operation != "join" && operation != "resume")
                throw new ArgumentException("Unknown room operation");
            ResumeRejected = false;
            _operation = operation;
            if (operation != "resume")
            {
                Phase = "lobby";
                Seat = "";
                Code = "";
                Token = "";
                Frame = null;
                _joinCode = (code ?? "").Trim();
                _secret = RoomNames.WithVersion(Guid.NewGuid().ToString("N").Substring(0, 20), _contentVersion);
            }
            SelectedCharacter = character;
            Connected = false;
            Busy = true;
            Leaving = false;
            Message = "연결 중…";
            _wait = 0;
        }

        public void Opened()
        {
            Connected = true;
            _wait = 0;
            if (_operation == "resume")
                Emit("join", ("code", Code), ("name", Token));
            else if (_operation == "join")
                Emit("join", ("code", _joinCode), ("name", _secret));
            else
                Emit("create", ("name", _secret));
        }

        public void Closed()
        {
            Connected = false;
            Busy = false;
            Leaving = false;
            Message = HasRoom ? "연결이 끊겼습니다. 재접속해 주세요." : "서버 연결을 확인하고 다시 시도해 주세요.";
        }

        public void Tick(float dt)
        {
            if (!Busy && !Leaving)
                return;
            _wait += dt;
            if (_wait < 12)
                return;
            Busy = false;
            Leaving = false;
            Message = HasRoom
                ? "응답이 늦습니다. 재접속으로 방 상태를 확인해 주세요."
                : "연결 시간이 초과됐습니다. 다시 시도해 주세요.";
        }

        public void Receive(Dictionary<string, object> message)
        {
            string type = Text(message, "type");
            if (type == "welcome")
            {
                string code = Text(message, "code");
                bool resuming = _operation == "resume";
                if (_operation == "" || code == "")
                    return;
                Code = code;
                if (!resuming)
                    Token = _secret;
                Sequence = -1;
                Frame = null;
                Busy = false;
                Message = "";
                CredentialsChanged?.Invoke();
                _operation = "";
                if (!resuming)
                    Select(SelectedCharacter);
                Emit("sync");
                return;
            }
            if (type == "left")
            {
                if (!HasRoom)
                    return;
                Code = Seat = Token = "";
                Phase = "lobby";
                Frame = null;
                Sequence = -1;
                Round = 0;
                Leaving = Busy = false;
                Message = "방에서 나왔습니다.";
                CredentialsChanged?.Invoke();
                return;
            }
            if (type == "error")
            {
                Message = Text(message, "message");
                Busy = false;
                Leaving = false;
                if (_operation == "resume" && HasRoom)
                {
                    ResumeRejected = true;
                    Connected = false;
                }
                return;
            }
            if (type != "state" || !HasRoom || Text(message, "code") != Code)
                return;
            string you = Text(message, "you");
            if (you != "black" && you != "white" || Seat != "" && you != Seat)
                return;
            Seat = you;
            long sequence = Convert.ToInt64(message["sequence"]);
            if (sequence < Sequence)
                return;
            Heartbeats++;
            if (sequence == Sequence)
                return;
            Sequence = sequence;
            Frame = message;
            Round = Convert.ToInt32(message["round"]);
            Phase = Text(message, "phase");
            Busy = false;
        }

        public void ClearRejectedResume()
        {
            if (!ResumeRejected)
                return;
            Code = Seat = Token = "";
            Frame = null;
            Sequence = -1;
            Round = 0;
            Phase = "lobby";
            ResumeRejected = false;
            Message = "저장한 방 정보를 지웠습니다.";
            CredentialsChanged?.Invoke();
        }

        public void Select(string kind)
        {
            SelectedCharacter = kind;
            if (Connected && HasRoom && Phase != "playing")
                Emit("setup", ("kind", kind));
        }

        public void Ready()
        {
            if (Connected && HasRoom && !Leaving && Phase != "playing")
                Emit("ready");
        }

        public void Chat(string text)
        {
            text = (text ?? "").Trim();
            if (Connected && HasRoom && !Leaving && text.Length > 0 && text.Length <= 200)
                Emit("chat", ("text", text));
        }

        /// <summary>A game message that only counts while both play. The round is added, so one from an old round can be told apart.</summary>
        public void Play(string type, params (string key, object value)[] fields)
        {
            if (!Connected || !BothConnected || Phase != "playing" || Leaving)
                return;
            var all = new (string, object)[fields.Length + 1];
            all[0] = ("round", Round);
            fields.CopyTo(all, 1);
            Emit(type, all);
        }

        public void Leave()
        {
            if (!Connected || !HasRoom || Leaving)
                return;
            Leaving = true;
            _wait = 0;
            Message = "퇴장 확인 중…";
            Emit("quit");
            Emit("leave");
        }

        public void Sync()
        {
            if (Connected && HasRoom)
                Emit("sync");
        }

        public bool BothConnected => PlayerFlag("black", "connected") && PlayerFlag("white", "connected");

        public bool PlayerFlag(string seat, string field)
        {
            var p = Players;
            return p.TryGetValue(seat, out var value)
                && value is Dictionary<string, object> d
                && d.TryGetValue(field, out var flag)
                && flag is bool b
                && b;
        }

        public Dictionary<string, object> Players =>
            Frame != null && Frame.TryGetValue("players", out var p)
                ? (Dictionary<string, object>)p
                : new Dictionary<string, object>();

        public static string Text(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var v) ? v?.ToString() ?? "" : "";

        private void Emit(string type, params (string key, object value)[] fields)
        {
            var m = new Dictionary<string, object> { { "type", type } };
            foreach (var f in fields)
                m[f.key] = f.value;
            Outbound?.Invoke(m);
        }
    }
}
