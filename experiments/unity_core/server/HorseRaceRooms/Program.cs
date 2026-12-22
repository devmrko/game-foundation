using System;
using GameFoundation.Core.HorseRace;
using GameFoundation.Rooms;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

// Friend-room server for the horse race (사계 마장): HorseRaceRoom rules on the shared room host.
// Listens on ROOMS_URL (default http://127.0.0.1:5190); nginx forwards wss://<site>/derby-rooms here.
var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("ROOMS_URL") ?? "http://127.0.0.1:5190");
var app = builder.Build();
app.MapRooms("/derby-rooms", (code, now, seed) => new HorseRaceRoom(code, now, seed));
app.Run();
