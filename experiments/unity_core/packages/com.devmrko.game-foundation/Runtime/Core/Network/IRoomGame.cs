using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Rules of one multi-person room, independent of sockets and engines. A host (for example GameFoundation.Rooms'
    /// RoomHub) creates rooms, routes "create"/"join"/"leave" to Join/Leave, passes every other message to Command,
    /// calls Tick a few times a second and sends State(name) to each person whenever Version changes.
    /// Times are seconds on the host's clock. People are identified by their display name within a room.
    /// </summary>
    public interface IRoomGame
    {
        string Code { get; }

        /// <summary>Bumped on every change the people in the room should see.</summary>
        int Version { get; }

        /// <summary>Joins or rejoins by name. Returns an error message for the person, or "" when accepted.</summary>
        string Join(string name, double now);

        void Leave(string name, double now);

        /// <summary>A game message (type plus fields: strings, whole numbers, booleans). Returns an error message, or "".</summary>
        string Command(string name, string type, IReadOnlyDictionary<string, object> fields, double now);

        void Tick(double now);

        /// <summary>True when the room can be removed (for example nobody has been connected for a while).</summary>
        bool Idle(double now);

        /// <summary>What one person sees. Must contain "type" = "state".</summary>
        Dictionary<string, object> State(string viewer, double now);
    }

    /// <summary>Clean display names for rooms: trimmed, at most <paramref name="max"/> characters.</summary>
    public static class RoomNames
    {
        public static string Clean(string name, int max = 8)
        {
            name = (name ?? string.Empty).Trim();
            return name.Length > max ? name.Substring(0, max) : name;
        }

        /// <summary>
        /// True when a secret name starts with the version of the content both sides build from a seed. A page left open
        /// over a release would build another course than its friend; the room turns it away in Join and asks for a reload.
        /// </summary>
        public static bool HasVersion(string name, string version)
            => name != null && name.StartsWith(WithVersion("", version), System.StringComparison.Ordinal);

        /// <summary>The dash ends the version, so "v1" is not taken for "v10".</summary>
        public static string WithVersion(string name, string version)
            => string.IsNullOrEmpty(version) ? name : version + "-" + name;
    }
}
