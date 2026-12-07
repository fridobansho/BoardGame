#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using BoardGame.Web.Models;
using BoardGame.Web.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;

namespace BoardGame.Tests.Implementations;

[TestFixture]
public class WebApiShould
{
    private string _tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"boardgame-webapi-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Test]
    public async Task ServeSessionRoomsAndLeaderboardEndpoints()
    {
        var dbPath = Path.Combine(_tempDir, "test_boardgame.db");
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(_ => new SessionManager(dbPath));

        await using var app = builder.Build();
        var sm = app.Services.GetRequiredService<SessionManager>();
        app.MapGet("/api/rooms", () => Microsoft.AspNetCore.Http.Results.Ok(sm.GetAvailableRooms()));
        app.MapGet("/api/leaderboard", (string? gameType, string? mode) =>
            Microsoft.AspNetCore.Http.Results.Ok(new
            {
                entries = sm.GetLeaderboard(gameType, mode),
                standings = sm.GetPlayerStandings(gameType)
            }));
        app.MapPost("/api/session/new", ([FromBody] CreateSessionRequest req) =>
        {
            var session = sm.CreateSession(
                req.GameType,
                req.Mode,
                req.AiDifficulty,
                req.Player1Name,
                req.Player2Name,
                isPublic: req.IsPublic ?? true,
                customWidth: req.CustomWidth,
                customHeight: req.CustomHeight,
                timerSeconds: req.TimerSeconds,
                variant: req.Variant);
            return Microsoft.AspNetCore.Http.Results.Ok(new
            {
                session = session.ToDto(),
                playerToken = session.Player1Token
            });
        });

        await app.StartAsync();
        try
        {
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
            var baseAddress = addresses!.Addresses.First();
            using var client = new HttpClient(new HttpClientHandler { UseProxy = false })
            {
                BaseAddress = new Uri(baseAddress)
            };

            var roomsRes = await client.GetAsync("/api/rooms");
            roomsRes.StatusCode.ShouldBe(HttpStatusCode.OK, await roomsRes.Content.ReadAsStringAsync());

            var lbRes = await client.GetAsync("/api/leaderboard");
            lbRes.StatusCode.ShouldBe(HttpStatusCode.OK);

            var createRes = await client.PostAsJsonAsync(
                "/api/session/new",
                new CreateSessionRequest("tictactoe", "solo", null, "TestPlayer", null, false, null, null, null, null));
            createRes.StatusCode.ShouldBe(HttpStatusCode.OK);

            using var json = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync());
            json.RootElement.GetProperty("session").GetProperty("id").GetString().ShouldNotBeNullOrWhiteSpace();
            json.RootElement.GetProperty("playerToken").GetString().ShouldNotBeNullOrWhiteSpace();
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
