using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    public sealed class GameEvent
    {
        public string Type { get; }
        public Dictionary<string, object> Payload { get; }

        public GameEvent(string type, Dictionary<string, object> payload = null)
        {
            Type = type ?? string.Empty;
            Payload = payload == null
                ? new Dictionary<string, object>()
                : DeepClone.CloneDictionary(payload);
        }

        public GameEvent Clone()
        {
            return new GameEvent(Type, Payload);
        }
    }

    public sealed class GameResult
    {
        public string Error { get; }
        public string ErrorCode { get; }
        public ErrorCategory? Category { get; }
        public IErrorDescriptor Descriptor { get; }
        public IReadOnlyList<GameEvent> Events { get; }

        public GameResult(
            string error = "",
            IReadOnlyList<GameEvent> events = null,
            string errorCode = "",
            ErrorCategory? category = null,
            IErrorDescriptor descriptor = null)
        {
            Descriptor = descriptor;
            Error = descriptor != null ? descriptor.SafeMessage : (error ?? string.Empty);
            ErrorCode = descriptor != null ? descriptor.Code : (errorCode ?? string.Empty);
            Category = descriptor != null ? descriptor.Category : category;
            var copied = new List<GameEvent>();
            if (events != null)
            {
                for (var i = 0; i < events.Count; i++)
                {
                    copied.Add(events[i].Clone());
                }
            }
            Events = copied;
        }

        public static GameResult Accepted(params GameEvent[] events)
        {
            return new GameResult(string.Empty, events, string.Empty);
        }

        public static GameResult Accepted(IReadOnlyList<GameEvent> events)
        {
            return new GameResult(string.Empty, events, string.Empty);
        }

        public static GameResult Rejected(IErrorDescriptor error)
        {
            if (error == null) throw new ArgumentNullException(nameof(error));
            return new GameResult(error.SafeMessage, null, error.Code, error.Category, error);
        }

        public static GameResult Rejected(string error, string errorCode = "", ErrorCategory category = ErrorCategory.Validation)
        {
            return new GameResult(error, null, errorCode, category);
        }
    }

    public sealed class DispatchOutcome
    {
        public string Error { get; }
        public string ErrorCode { get; }
        public ErrorCategory? Category { get; }
        public IErrorDescriptor Descriptor { get; }
        public int Revision { get; }
        public IReadOnlyList<GameEvent> Events { get; }

        public DispatchOutcome(
            string error,
            string errorCode,
            int revision,
            IReadOnlyList<GameEvent> events,
            ErrorCategory? category = null,
            IErrorDescriptor descriptor = null)
        {
            Error = error ?? string.Empty;
            ErrorCode = errorCode ?? string.Empty;
            Category = category;
            Descriptor = descriptor;
            Revision = revision;
            Events = events ?? Array.Empty<GameEvent>();
        }
    }

    public sealed class AdvanceOutcome
    {
        public string Error { get; }
        public int Revision { get; }
        public IReadOnlyList<GameEvent> Events { get; }

        public AdvanceOutcome(string error, int revision, IReadOnlyList<GameEvent> events)
        {
            Error = error ?? string.Empty;
            Revision = revision;
            Events = events ?? Array.Empty<GameEvent>();
        }
    }

    /// <summary>
    /// Five-operation game execution contract (dispatch/advance/view/snapshot/restore).
    /// </summary>
    public interface IGameKit
    {
        string KitId { get; }
        int KitVersion { get; }
        string InitializationError { get; }
        GameResult Dispatch(string player, Dictionary<string, object> command);
        IReadOnlyList<GameEvent> Advance(double seconds);
        Dictionary<string, object> View(string viewer);
        Dictionary<string, object> Snapshot();
        string Restore(Dictionary<string, object> data);
    }

    /// <summary>
    /// Template-method base class mirroring spring-foundation's interface -> abstract class -> implementation layering.
    /// Enforces initialization guard, command type presence, finite timestep check, and BusinessException mapping
    /// before delegating to concrete genre kit hooks.
    /// </summary>
    public abstract class AbstractGameKit : IGameKit
    {
        public abstract string KitId { get; }
        public virtual int KitVersion => 1;
        public virtual string InitializationError { get; protected set; } = string.Empty;

        public GameResult Dispatch(string player, Dictionary<string, object> command)
        {
            if (!string.IsNullOrEmpty(InitializationError))
            {
                return GameResult.Rejected(InitializationError, "initialization_error", ErrorCategory.Unavailable);
            }
            if (command == null || !GameSession.TryGetString(command, "type", out var commandType) || string.IsNullOrEmpty(commandType))
            {
                return GameResult.Rejected(FoundationErrors.InvalidCommand);
            }
            try
            {
                return DoDispatch(player ?? string.Empty, commandType, command);
            }
            catch (GameBusinessException ex)
            {
                return GameResult.Rejected(ex.Error);
            }
        }

        public IReadOnlyList<GameEvent> Advance(double seconds)
        {
            if (!string.IsNullOrEmpty(InitializationError)
                || double.IsNaN(seconds)
                || double.IsInfinity(seconds)
                || seconds <= 0.0
                || seconds > 1.0)
            {
                return Array.Empty<GameEvent>();
            }
            return DoAdvance(seconds);
        }

        public Dictionary<string, object> View(string viewer)
        {
            return DoView(viewer ?? string.Empty);
        }

        public Dictionary<string, object> Snapshot()
        {
            return DoSnapshot();
        }

        public string Restore(Dictionary<string, object> data)
        {
            if (data == null)
            {
                return FoundationErrors.SnapshotMismatch.SafeMessage;
            }
            try
            {
                return DoRestore(data);
            }
            catch (GameBusinessException ex)
            {
                return ex.Error.SafeMessage;
            }
        }

        protected abstract GameResult DoDispatch(string player, string commandType, Dictionary<string, object> command);

        protected virtual IReadOnlyList<GameEvent> DoAdvance(double seconds)
        {
            return Array.Empty<GameEvent>();
        }

        protected abstract Dictionary<string, object> DoView(string viewer);

        protected abstract Dictionary<string, object> DoSnapshot();

        protected virtual string DoRestore(Dictionary<string, object> data)
        {
            return FoundationErrors.RestoreUnsupported.SafeMessage;
        }
    }

    /// <summary>
    /// Trusted local/authority session boundary mirroring GFGameSession:
    /// revision guard, deep-copy isolation, kit/format checks, and atomic rejection.
    /// </summary>
    public sealed class GameSession
    {
        private const long MaxSafeRevision = 9007199254740000L;
        private readonly IGameKit _kit;

        public event Action Changed;
        public event Action<GameEvent> Occurred;

        public int Revision { get; private set; }

        public GameSession(IGameKit kit)
        {
            _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        }

        public DispatchOutcome Dispatch(string player, Dictionary<string, object> command, int expectedRevision = -1)
        {
            if (!string.IsNullOrEmpty(_kit.InitializationError))
            {
                return Failure(_kit.InitializationError, "initialization_error", ErrorCategory.Unavailable, null);
            }
            if (expectedRevision >= 0 && expectedRevision != Revision)
            {
                var err = FoundationErrors.StaleRevision;
                return Failure(err.SafeMessage, err.Code, err.Category, err);
            }
            var clonedCommand = command == null
                ? new Dictionary<string, object>()
                : DeepClone.CloneDictionary(command);
            var result = _kit.Dispatch(player ?? string.Empty, clonedCommand);
            if (!string.IsNullOrEmpty(result.Error))
            {
                return Failure(result.Error, result.ErrorCode, result.Category, result.Descriptor);
            }
            Revision += 1;
            var emitted = CloneEvents(result.Events);
            Publish(emitted);
            return new DispatchOutcome(string.Empty, string.Empty, Revision, CloneEvents(emitted));
        }

        public AdvanceOutcome Advance(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0 || seconds > 1.0)
            {
                return new AdvanceOutcome(FoundationErrors.InvalidTimeStep.SafeMessage, Revision, Array.Empty<GameEvent>());
            }
            if (!string.IsNullOrEmpty(_kit.InitializationError))
            {
                return new AdvanceOutcome(_kit.InitializationError, Revision, Array.Empty<GameEvent>());
            }
            var events = CloneEvents(_kit.Advance(seconds));
            Revision += 1;
            Publish(events);
            return new AdvanceOutcome(string.Empty, Revision, CloneEvents(events));
        }

        public Dictionary<string, object> View(string viewer = "")
        {
            return new Dictionary<string, object>
            {
                ["kit"] = _kit.KitId,
                ["revision"] = Revision,
                ["state"] = DeepClone.CloneDictionary(_kit.View(viewer ?? string.Empty))
            };
        }

        public Dictionary<string, object> Snapshot()
        {
            return new Dictionary<string, object>
            {
                ["format"] = 1,
                ["kit"] = _kit.KitId,
                ["kit_version"] = _kit.KitVersion,
                ["revision"] = Revision,
                ["data"] = DeepClone.CloneDictionary(_kit.Snapshot())
            };
        }

        public string Restore(Dictionary<string, object> data)
        {
            if (data == null)
            {
                return FoundationErrors.SnapshotMismatch.SafeMessage;
            }
            if (!TryGetWholeNumber(data, "format", out var format) || format != 1)
            {
                return FoundationErrors.SnapshotMismatch.SafeMessage;
            }
            if (!TryGetString(data, "kit", out var kitId) || kitId != _kit.KitId)
            {
                return FoundationErrors.SnapshotMismatch.SafeMessage;
            }
            if (!TryGetWholeNumber(data, "kit_version", out var kitVersion) || kitVersion != _kit.KitVersion)
            {
                return FoundationErrors.SnapshotMismatch.SafeMessage;
            }
            if (!TryGetWholeNumber(data, "revision", out var savedRevision)
                || savedRevision < 0
                || savedRevision > MaxSafeRevision
                || savedRevision > int.MaxValue - 1)
            {
                return "저장된 리비전 또는 상태가 올바르지 않습니다.";
            }
            if (!data.TryGetValue("data", out var rawInner) || !(rawInner is Dictionary<string, object> innerData))
            {
                return "저장된 리비전 또는 상태가 올바르지 않습니다.";
            }
            var error = _kit.Restore(DeepClone.CloneDictionary(innerData));
            if (!string.IsNullOrEmpty(error))
            {
                return error;
            }
            // Invalidate local stale commands instead of rewinding revision.
            Revision = Math.Max(Revision, (int)savedRevision) + 1;
            Publish(Array.Empty<GameEvent>());
            return string.Empty;
        }

        private void Publish(IReadOnlyList<GameEvent> events)
        {
            for (var i = 0; i < events.Count; i++)
            {
                Occurred?.Invoke(events[i].Clone());
            }
            Changed?.Invoke();
        }

        private DispatchOutcome Failure(string error, string errorCode, ErrorCategory? category, IErrorDescriptor descriptor)
        {
            return new DispatchOutcome(error, errorCode, Revision, Array.Empty<GameEvent>(), category, descriptor);
        }

        private static List<GameEvent> CloneEvents(IReadOnlyList<GameEvent> source)
        {
            var copy = new List<GameEvent>();
            if (source == null)
            {
                return copy;
            }
            for (var i = 0; i < source.Count; i++)
            {
                copy.Add(source[i].Clone());
            }
            return copy;
        }

        internal static bool TryGetString(Dictionary<string, object> dict, string key, out string value)
        {
            value = null;
            if (dict == null || !dict.TryGetValue(key, out var raw) || !(raw is string s))
            {
                return false;
            }
            value = s;
            return true;
        }

        internal static bool TryGetWholeNumber(Dictionary<string, object> dict, string key, out long value)
        {
            value = 0;
            if (dict == null || !dict.TryGetValue(key, out var raw) || raw == null)
            {
                return false;
            }
            switch (raw)
            {
                case int i:
                    value = i;
                    return true;
                case long l:
                    value = l;
                    return true;
                case double d:
                    if (double.IsNaN(d) || double.IsInfinity(d) || Math.Floor(d) != d)
                    {
                        return false;
                    }
                    value = (long)d;
                    return true;
                default:
                    return false;
            }
        }
    }

    internal static class DeepClone
    {
        public static object CloneValue(object value)
        {
            if (value == null)
            {
                return null;
            }
            if (value is Dictionary<string, object> dict)
            {
                return CloneDictionary(dict);
            }
            if (value is List<object> list)
            {
                var copy = new List<object>(list.Count);
                for (var i = 0; i < list.Count; i++)
                {
                    copy.Add(CloneValue(list[i]));
                }
                return copy;
            }
            if (value is List<string> strList)
            {
                return new List<string>(strList);
            }
            return value;
        }

        public static Dictionary<string, object> CloneDictionary(Dictionary<string, object> source)
        {
            var copy = new Dictionary<string, object>(source.Count);
            foreach (var kv in source)
            {
                copy[kv.Key] = CloneValue(kv.Value);
            }
            return copy;
        }
    }
}
