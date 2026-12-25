#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BoardGame.Library.Implementations;
using BoardGame.Web.Models;
using BoardGame.Web.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;

namespace BoardGame.Tests.Implementations;

[TestFixture]
public class WebApiShould
{
    private string _tempDir = null!;
    private string _dbPath = null!;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private SessionManager _sm = null!;
    private string _baseUrl = null!;

    private static string ResolveWebContentRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "BoardGame", "BoardGame.Web");
            if (Directory.Exists(Path.Combine(candidate, "wwwroot"))) return candidate;
            var alt = Path.Combine(dir.FullName, "BoardGame.Web");
            if (Directory.Exists(Path.Combine(alt, "wwwroot"))) return alt;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate BoardGame.Web/wwwroot");
    }

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"boardgame-webapi-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "test_boardgame.db");
        _sm = new SessionManager(_dbPath);

        var contentRoot = ResolveWebContentRoot();
        var addonsDir = AddonCatalogService.ResolveAddonsDirectory(contentRoot, "addons");
        var addonCatalog = AddonCatalogService.LoadFromDirectory(GamePluginRegistry.Default, addonsDir, new AddonsOptions());

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = contentRoot
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        BoardGameWebApp.ConfigureServices(builder.Services, addonCatalog, _sm);

        _app = builder.Build();
        BoardGameWebApp.ConfigureApp(_app, addonCatalog);
        await _app.StartAsync();

        var addresses = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
        _baseUrl = addresses!.Addresses.First();
        _client = new HttpClient(new HttpClientHandler { UseProxy = false })
        {
            BaseAddress = new Uri(_baseUrl),
            Timeout = TimeSpan.FromSeconds(10)
        };
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _client?.Dispose();
        if (_app != null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
        _sm?.Dispose();
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, recursive: true); } catch { }
        }
    }

    [Test]
    public async Task ServeCatalogInfoApkAndApiNotFoundJson()
    {
        var catalogRes = await _client.GetAsync("/api/catalog");
        catalogRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await catalogRes.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("games").GetArrayLength().ShouldBe(24);
            doc.RootElement.GetProperty("addons").GetArrayLength().ShouldBe(6);
        }

        var infoRes = await _client.GetAsync("/api/info");
        infoRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var info = JsonDocument.Parse(await infoRes.Content.ReadAsStringAsync()))
        {
            info.RootElement.TryGetProperty("androidApkAvailable", out _).ShouldBeTrue();
        }

        var apkRes = await _client.GetAsync("/api/android/apk", HttpCompletionOption.ResponseHeadersRead);
        if (apkRes.StatusCode == HttpStatusCode.OK)
        {
            apkRes.Content.Headers.ContentType?.MediaType.ShouldBe("application/vnd.android.package-archive");
        }
        else
        {
            apkRes.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        var missingRes = await _client.GetAsync("/api/does-not-exist");
        missingRes.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        missingRes.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
    }

    [Test]
    public async Task ExecuteFullSessionLifecycleWithValidationErrorsAndTokenAuth()
    {
        // Bad create -> 400
        var nullCreate = await _client.PostAsync("/api/session/new", new StringContent("null", System.Text.Encoding.UTF8, "application/json"));
        nullCreate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Missing session -> 404
        (await _client.GetAsync("/api/session/nonexistent-id")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Create pass-and-play Tic-Tac-Toe session
        var createRes = await _client.PostAsJsonAsync(
            "/api/session/new",
            new CreateSessionRequest("tictactoe", "pass-and-play", "smart", "ApiAlice", "ApiBob", true, null, null, null, "standard"));
        createRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        string sessionId, p1Token;
        using (var createDoc = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()))
        {
            sessionId = createDoc.RootElement.GetProperty("session").GetProperty("id").GetString()!;
            p1Token = createDoc.RootElement.GetProperty("playerToken").GetString()!;
        }

        (await _client.GetAsync($"/api/session/{sessionId}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Hint + Move + Invalid Move + Undo
        var hintRes = await _client.PostAsJsonAsync($"/api/session/{sessionId}/hint", new HintRequest(p1Token, "neutral"));
        hintRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        var moveRes = await _client.PostAsJsonAsync($"/api/session/{sessionId}/move", new MoveRequest(0, 0, p1Token));
        moveRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Duplicate move on occupied square -> 400
        var dupRes = await _client.PostAsJsonAsync($"/api/session/{sessionId}/move", new MoveRequest(0, 0, p1Token));
        dupRes.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var undoRes = await _client.PostAsJsonAsync($"/api/session/{sessionId}/undo", new UndoRequest(p1Token));
        undoRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Reaction, Chat, Predict (happy + 400 validation)
        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/reaction", new ReactionRequest(""))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/reaction", new ReactionRequest("🔥"))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/chat", new ChatRequest("  ", "ApiAlice"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/chat", new ChatRequest("GLHF!", "ApiAlice"))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/predict", new PredictionRequest(9))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/predict", new PredictionRequest(0))).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Reset & Reset-Series (spectator rejected, authorized succeeds)
        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/reset", new ResetRequest(false, "spectator"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/reset", new ResetRequest(false, p1Token))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/reset-series", new ResetRequest(false, "spectator"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync($"/api/session/{sessionId}/reset-series", new ResetRequest(false, p1Token))).StatusCode.ShouldBe(HttpStatusCode.OK);

        // AI step on non-AI session returns 400
        (await _client.PostAsync($"/api/session/{sessionId}/ai-step", null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Player lookup works for non-room session
        var lookupRes = await _client.GetAsync("/api/player/session?name=ApiAlice");
        lookupRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var lookupDoc = JsonDocument.Parse(await lookupRes.Content.ReadAsStringAsync()))
        {
            lookupDoc.RootElement.GetProperty("found").GetBoolean().ShouldBeTrue();
        }

        // Leaderboard returns entries/standings/dailyDate
        var lbRes = await _client.GetAsync("/api/leaderboard?gameType=tictactoe");
        lbRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var lbDoc = JsonDocument.Parse(await lbRes.Content.ReadAsStringAsync()))
        {
            lbDoc.RootElement.TryGetProperty("entries", out _).ShouldBeTrue();
            lbDoc.RootElement.TryGetProperty("standings", out _).ShouldBeTrue();
            lbDoc.RootElement.GetProperty("dailyDate").GetString().ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Test]
    public async Task EnforceRoomRedactionBlockTokenTheftAndStreamSpectatorCountViaSse()
    {
        // Create Battleship room
        var createRes = await _client.PostAsJsonAsync(
            "/api/session/new",
            new CreateSessionRequest("battleship", "room", "smart", "RoomHostUnique", null, true, null, null, null, "standard"));
        createRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        string sessionId, roomCode, hostToken;
        using (var doc = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()))
        {
            var s = doc.RootElement.GetProperty("session");
            sessionId = s.GetProperty("id").GetString()!;
            roomCode = s.GetProperty("roomCode").GetString()!;
            hostToken = doc.RootElement.GetProperty("playerToken").GetString()!;
        }

        // /api/rooms lists waiting room
        var roomsText = await (await _client.GetAsync("/api/rooms")).Content.ReadAsStringAsync();
        roomsText.ShouldContain(roomCode);

        // /api/player/session MUST NOT leak room token by name
        var theftRes = await _client.GetAsync("/api/player/session?name=RoomHostUnique");
        using (var theftDoc = JsonDocument.Parse(await theftRes.Content.ReadAsStringAsync()))
        {
            theftDoc.RootElement.GetProperty("found").GetBoolean().ShouldBeFalse();
        }

        // Missing room code -> 400 / unknown -> 404
        (await _client.PostAsJsonAsync("/api/room/join", new JoinRoomRequest("", "Guest"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync("/api/room/join", new JoinRoomRequest("ZZZZ", "Guest"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Valid join
        var joinRes = await _client.PostAsJsonAsync("/api/room/join", new JoinRoomRequest(roomCode, "RoomGuest"));
        joinRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Host SSE stream with ?playerToken shows own ships ('S')
        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        using (var hostReq = new HttpRequestMessage(HttpMethod.Get, $"/api/session/{sessionId}/stream?playerToken={Uri.EscapeDataString(hostToken)}"))
        using (var hostStreamRes = await _client.SendAsync(hostReq, HttpCompletionOption.ResponseHeadersRead, cts.Token))
        {
            hostStreamRes.StatusCode.ShouldBe(HttpStatusCode.OK);
            hostStreamRes.Content.Headers.ContentType?.MediaType.ShouldBe("text/event-stream");
            using var reader = new StreamReader(await hostStreamRes.Content.ReadAsStreamAsync(cts.Token));
            var line = await reader.ReadLineAsync(cts.Token);
            line.ShouldNotBeNull();
            line!.StartsWith("data: ").ShouldBeTrue();
            line.ShouldContain("\"S\"");
        }

        // Spectator SSE stream increments count and hides all unhit ships ('S')
        var session = _sm.GetSession(sessionId)!;
        using (var specClient = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(_baseUrl), Timeout = TimeSpan.FromSeconds(5) })
        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        using (var specReq = new HttpRequestMessage(HttpMethod.Get, $"/api/session/{sessionId}/stream?spectator=true"))
        using (var specStreamRes = await specClient.SendAsync(specReq, HttpCompletionOption.ResponseHeadersRead, cts.Token))
        {
            using var reader = new StreamReader(await specStreamRes.Content.ReadAsStreamAsync(cts.Token));
            var line = await reader.ReadLineAsync(cts.Token);
            line.ShouldNotBeNull();
            line!.ShouldNotContain("\"S\"");
            session.SpectatorCount.ShouldBeGreaterThanOrEqualTo(1);
            cts.Cancel();
        }

        // Allow disconnect handler to decrement spectator count (send a reaction to flush broken pipe if Kestrel hasn't polled FIN yet)
        session.SendReaction("👋");
        for (int i = 0; i < 40 && session.SpectatorCount > 0; i++)
        {
            await Task.Delay(50);
            if (i == 10) session.SendReaction("👋");
        }
        session.SpectatorCount.ShouldBe(0);

        // /api/player/stream rejects blank name with 400
        (await _client.GetAsync("/api/player/stream?name=")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
