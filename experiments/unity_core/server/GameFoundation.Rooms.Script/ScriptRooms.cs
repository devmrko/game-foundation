using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameFoundation.Core;
using Jint;
using Jint.Native;
using Jint.Native.Object;

namespace GameFoundation.Rooms
{
    /// <summary>
    /// Rooms whose rules are JavaScript modules, so a web game and its room server run the same file.
    /// The entry module exports createRoom(code, now, rng) and returns an object with: version, join(name, now),
    /// leave(name, now), command(name, type, fields, now), tick(now), idle(now) and state(name, now) — the same contract as
    /// IRoomGame. join and command return an error text or ''. rng() is unpredictable, for cards dealt to real people.
    /// RoomHub touches all rooms under one lock, so the rooms of one hub share one engine; do not share it between hubs.
    /// </summary>
    public sealed class ScriptRooms
    {
        private static readonly Regex Local = new Regex(@"(from\s*['""])\./", RegexOptions.CultureInvariant);
        private readonly Engine _engine;
        private readonly JsValue _create, _parse, _stringify, _rng;

        /// <param name="modules">File name to source, for example "room.mjs". They may import each other as './name.mjs'.</param>
        public ScriptRooms(IReadOnlyDictionary<string, string> modules, string entry)
        {
            // A rule that never ends would stop every room; it is cut off and RoomHub removes that room.
            _engine = new Engine(o => o.TimeoutInterval(TimeSpan.FromSeconds(2)).LimitRecursion(256).Strict());
            foreach (var m in modules) _engine.Modules.Add(m.Key, Local.Replace(m.Value, "$1"));
            _create = _engine.Modules.Import(entry).Get("createRoom");
            var json = _engine.Evaluate("JSON").AsObject();
            _parse = json.Get("parse");
            _stringify = json.Get("stringify");
            _rng = JsValue.FromObject(_engine, new Func<double>(() => RandomNumberGenerator.GetInt32(int.MaxValue) / (double)int.MaxValue));
        }

        /// <summary>Reads the *.mjs files embedded in an assembly; the LogicalName of each is its file name.</summary>
        public static ScriptRooms FromResources(Assembly assembly, string entry)
        {
            var modules = new Dictionary<string, string>();
            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (!name.EndsWith(".mjs", StringComparison.Ordinal)) continue;
                using var reader = new StreamReader(assembly.GetManifestResourceStream(name));
                modules[name] = reader.ReadToEnd();
            }
            return new ScriptRooms(modules, entry);
        }

        /// <summary>Pass this to MapRooms. The hub's seed is not used: a seed can be guessed.</summary>
        public IRoomGame Create(string code, double now, int seed) => new Room(this, code, _engine.Invoke(_create, code, now, _rng).AsObject());

        private sealed class Room : IRoomGame
        {
            private readonly ScriptRooms _owner;
            private readonly ObjectInstance _room;

            public Room(ScriptRooms owner, string code, ObjectInstance room) { _owner = owner; Code = code; _room = room; }

            public string Code { get; }
            public int Version => (int)_room.Get("version").AsNumber();
            public string Join(string name, double now) => Call("join", name, now).AsString();
            public void Leave(string name, double now) => Call("leave", name, now);
            public void Tick(double now) => Call("tick", now);
            public bool Idle(double now) => Call("idle", now).AsBoolean();

            public string Command(string name, string type, IReadOnlyDictionary<string, object> fields, double now)
                => Call("command", name, type, _owner._engine.Invoke(_owner._parse, JsonSerializer.Serialize(fields)), now).AsString();

            public Dictionary<string, object> State(string viewer, double now)
                => JsonSerializer.Deserialize<Dictionary<string, object>>(_owner._engine.Invoke(_owner._stringify, Call("state", viewer, now)).AsString());

            private JsValue Call(string method, params object[] arguments) => _owner._engine.Invoke(_room.Get(method), _room, arguments);
        }
    }
}
