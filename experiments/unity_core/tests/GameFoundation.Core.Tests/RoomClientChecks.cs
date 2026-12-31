using System;
using System.Collections.Generic;
using GameFoundation.Core;

namespace GameFoundation.Core.Tests
{
    internal static partial class Program
    {
        private static void RunRoomClientChecks()
        {
            var sent = new List<Dictionary<string, object>>();
            var room = new GuestRoomClient("v1") { Outbound = sent.Add };
            room.Begin("join", "frost", "1234");
            room.Opened();
            Check(
                (string)sent[0]["code"] == "1234"
                    && ((string)sent[0]["name"]).Length == 23
                    && RoomNames.HasVersion((string)sent[0]["name"], "v1")
                    && !RoomNames.HasVersion((string)sent[0]["name"], "v2"),
                "room join sends the typed code and a secret name marked with the content version"
            );
            Check(
                !RoomNames.HasVersion("v10-0abc", "v1")
                    && !RoomNames.HasVersion("v1-0abc", "v10")
                    && !RoomNames.HasVersion("v10abc", "v1")
                    && RoomNames.HasVersion("abc", "")
                    && !RoomNames.HasVersion(null, "v1"),
                "a version is never taken for a longer or shorter one"
            );
            room.Receive(
                new Dictionary<string, object>
                {
                    { "type", "welcome" },
                    { "code", "1234" },
                    { "name", "ignored" },
                }
            );
            Check(
                (string)sent[1]["type"] == "setup" && (string)sent[1]["kind"] == "frost",
                "chosen servant is sent after joining"
            );
            var f = RoomFrame(10, "playing");
            room.Receive(f);
            Check(room.Seat == "white" && room.Round == 3, "server assigns white seat and round");
            long heartbeat = room.Heartbeats;
            room.Receive(RoomFrame(10, "finished"));
            Check(
                room.Heartbeats == heartbeat + 1 && room.Phase == "playing",
                "idle sync counts as liveness without replacing equal snapshot"
            );
            room.Receive(RoomFrame(9, "finished"));
            Check(room.Heartbeats == heartbeat + 1, "old snapshots do not refresh liveness");
            Check(room.Sequence == 10 && room.Phase == "playing", "stale snapshot cannot replace newer play state");
            var impostor = RoomFrame(11, "finished");
            impostor["you"] = "black";
            room.Receive(impostor);
            Check(room.Sequence == 10, "other seat snapshot ignored");
            impostor["you"] = "white";
            impostor["code"] = "other";
            room.Receive(impostor);
            Check(room.Sequence == 10, "other room snapshot ignored");
            int before = sent.Count;
            room.Play("input", ("seq", 72), ("x", 1.0));
            Check(
                sent.Count == before + 1 && (int)sent[sent.Count - 1]["round"] == 3 && (int)sent[sent.Count - 1]["seq"] == 72,
                "online input carries authority round"
            );
            ((Dictionary<string, object>)room.Players["black"])["connected"] = false;
            before = sent.Count;
            room.Play("input", ("seq", 73));
            Check(sent.Count == before, "no movement while peer disconnected");
            room.Leave();
            Check(room.HasRoom && room.Leaving, "leave keeps credentials until ACK");
            room.Receive(new Dictionary<string, object> { { "type", "left" } });
            Check(!room.HasRoom && !room.Leaving, "ACK clears room credentials");
            room.Begin("create", "listener");
            Check(room.Phase == "lobby", "new room clears old playing phase");
            room.Closed();
            room.Tick(20);
            Check(!room.Busy, "connection failure permits explicit retry");
            room.Restore("1234", "test-only-resume");
            room.Begin("resume", "stout");
            room.Opened();
            Check(
                (string)sent[sent.Count - 1]["type"] == "join" && (string)sent[sent.Count - 1]["name"] == "test-only-resume",
                "resume reuses credential without creating another room"
            );
            room.Receive(
                new Dictionary<string, object> { { "type", "error" }, { "message", "다시 참가할 방을 찾지 못했습니다." } }
            );
            Check(
                room.HasRoom && room.ResumeRejected && !room.Connected,
                "server rejection preserves credential until explicit user reset"
            );
            room.ClearRejectedResume();
            Check(!room.HasRoom && !room.ResumeRejected, "explicit reset escapes expired room credential loop");
        }

        private static Dictionary<string, object> RoomFrame(int seq, string phase)
        {
            return new Dictionary<string, object>
            {
                { "type", "state" },
                { "code", "1234" },
                { "you", "white" },
                { "round", 3 },
                { "phase", phase },
                { "sequence", seq },
                {
                    "players",
                    new Dictionary<string, object>
                    {
                        {
                            "black",
                            new Dictionary<string, object> { { "connected", true } }
                        },
                        {
                            "white",
                            new Dictionary<string, object> { { "connected", true } }
                        },
                    }
                },
            };
        }
    }
}
