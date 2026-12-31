using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace GameFoundation.Rooms
{
    /// <summary>The whole program of a game's friend-room server: one call from Program.cs.</summary>
    public static class RoomServer
    {
        /// <summary>
        /// Serves the rooms at <paramref name="path"/> until the program is stopped.
        /// Listens on ROOMS_URL, or on 127.0.0.1:<paramref name="port"/> when it is not set; a web server in front forwards wss:// to it.
        /// </summary>
        public static void Run(string[] args, string path, int port, RoomHub.RoomFactory factory, RoomHub.Options options = null)
        {
            var builder = WebApplication.CreateSlimBuilder(args);
            builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("ROOMS_URL") ?? $"http://127.0.0.1:{port}");
            var app = builder.Build();
            app.MapRooms(path, factory, options);
            app.Run();
        }
    }
}
