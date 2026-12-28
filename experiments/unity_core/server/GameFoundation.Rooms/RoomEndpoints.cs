using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace GameFoundation.Rooms
{
    /// <summary>ASP.NET wiring: app.MapRooms("/my-rooms", (code, now, seed) => new MyRoom(code, now, seed)).</summary>
    public static class RoomEndpoints
    {
        /// <summary>
        /// Serves WebSocket rooms at <paramref name="path"/> and a health text at path + "/health",
        /// and moves the rooms on every PumpSeconds until the app stops.
        /// </summary>
        public static RoomHub MapRooms(this WebApplication app, string path, RoomHub.RoomFactory factory, RoomHub.Options options = null)
        {
            var hub = new RoomHub(factory, options);
            app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
            app.MapGet(path + "/health", () => Results.Text($"ok rooms={hub.RoomCount} connections={hub.ConnectionCount}"));
            app.Map(path, async context =>
            {
                if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = 400; return; }
                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                await hub.Serve(socket, context.RequestAborted);
            });
            var stop = app.Lifetime.ApplicationStopping;
            _ = Task.Run(async () =>
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(hub.PumpSeconds));
                while (await timer.WaitForNextTickAsync(stop))
                {
                    try { hub.Pump(); }
                    catch (Exception e) { Console.Error.WriteLine($"rooms pump: {e.Message}"); }
                }
            }, CancellationToken.None);
            return hub;
        }
    }
}
