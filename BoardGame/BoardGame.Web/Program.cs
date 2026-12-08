using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using BoardGame.Library.Implementations;
using BoardGame.Web.Models;
using BoardGame.Web.Services;
using Microsoft.Extensions.FileProviders;

// Dynamically locate content root directory containing wwwroot
string? contentRoot = null;
var candidates = new[]
{
    AppContext.BaseDirectory,
    Directory.GetCurrentDirectory(),
    Path.Combine(AppContext.BaseDirectory, "wwwroot"),
    Path.Combine(Directory.GetCurrentDirectory(), "publish"),
    Path.Combine(Directory.GetCurrentDirectory(), "BoardGame", "BoardGame.Web"),
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..")
};

foreach (var dir in candidates)
{
    if (Directory.Exists(Path.Combine(dir, "wwwroot")))
    {
        contentRoot = Path.GetFullPath(dir);
        break;
    }
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = contentRoot ?? Directory.GetCurrentDirectory()
});

// Native systemd service integration (sd_notify, lifecycle, journal logging)
builder.Host.UseSystemd();

// Ensure JSON serialization is consistently camelCase everywhere
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
});

var addonsOptions = builder.Configuration.GetSection("Addons").Get<AddonsOptions>() ?? new AddonsOptions();
var resolvedAddonsDir = AddonCatalogService.ResolveAddonsDirectory(builder.Environment.ContentRootPath, addonsOptions.Directory);
var addonCatalogService = AddonCatalogService.LoadFromDirectory(GamePluginRegistry.Default, resolvedAddonsDir, addonsOptions);
builder.Services.AddSingleton(addonCatalogService);

builder.Services.AddSingleton<SessionManager>();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Prevent mobile browser caching during local development
        ctx.Context.Response.Headers.Append("Cache-Control", "no-cache, no-store, must-revalidate");
        ctx.Context.Response.Headers.Append("Pragma", "no-cache");
        ctx.Context.Response.Headers.Append("Expires", "0");
    }
});

foreach (var pack in addonCatalogService.LoadedPacks)
{
    string packWwwRoot = Path.Combine(pack.PackDirectory, "wwwroot");
    if (Directory.Exists(packWwwRoot))
    {
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(packWwwRoot),
            RequestPath = $"/addons/{pack.Id}",
            OnPrepareResponse = ctx =>
            {
                ctx.Context.Response.Headers.Append("Cache-Control", "no-cache, no-store, must-revalidate");
                ctx.Context.Response.Headers.Append("Pragma", "no-cache");
                ctx.Context.Response.Headers.Append("Expires", "0");
            }
        });
    }
}

var jsonOpts = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true
};

// REST Endpoints
app.MapGet("/api/catalog", (AddonCatalogService catalog) =>
{
    return Results.Ok(catalog.BuildCatalog(GamePluginRegistry.Default));
});
app.MapPost("/api/session/new", (CreateSessionRequest req, SessionManager sm) =>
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
        variant: req.Variant,
        aiStance: req.AiStance,
        hintsEnabled: req.HintsEnabled ?? true
    );
    return Results.Ok(new
    {
        session = session.ToDto(),
        playerToken = session.Player1Token
    });
});

app.MapGet("/api/rooms", (SessionManager sm) =>
{
    return Results.Ok(sm.GetAvailableRooms());
});

app.MapGet("/api/leaderboard", (string? gameType, string? mode, SessionManager sm) =>
{
    return Results.Ok(new
    {
        entries = sm.GetLeaderboard(gameType, mode),
        standings = sm.GetPlayerStandings(gameType),
        dailyDate = DateTime.UtcNow.ToString("yyyy-MM-dd")
    });
});

app.MapGet("/api/session/{id}", (string id, string? playerToken, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });
    return Results.Ok(session.ToDto(playerToken));
});

app.MapPost("/api/session/{id}/move", (string id, MoveRequest req, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    var (success, error) = session.MakeMove(
        req.X,
        req.Y,
        req.PlayerToken,
        req.ToX,
        req.ToY,
        req.Placements,
        req.IsPass ?? false,
        req.Digit
    );
    if (!success)
    {
        return Results.BadRequest(new { error, session = session.ToDto(req.PlayerToken) });
    }

    return Results.Ok(new { success = true, session = session.ToDto(req.PlayerToken) });
});

app.MapPost("/api/session/{id}/ai-step", (string id, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    var (success, error) = session.StepAiMove();
    if (!success)
    {
        return Results.BadRequest(new { error, session = session.ToDto() });
    }

    return Results.Ok(new { success = true, session = session.ToDto() });
});

app.MapPost("/api/session/{id}/reset", (string id, ResetRequest? req, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    session.Reset(req?.IsRematch ?? false);
    return Results.Ok(new { success = true, session = session.ToDto() });
});

app.MapPost("/api/session/{id}/reset-series", (string id, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    session.ResetSeries();
    return Results.Ok(new { success = true, session = session.ToDto() });
});

app.MapPost("/api/session/{id}/undo", (string id, UndoRequest? req, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    var (success, error) = session.Undo(req?.PlayerToken);
    if (!success)
    {
        return Results.BadRequest(new { error, session = session.ToDto(req?.PlayerToken) });
    }

    return Results.Ok(new { success = true, session = session.ToDto(req?.PlayerToken) });
});

app.MapPost("/api/session/{id}/hint", (string id, HintRequest? req, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    var (success, error, hint) = session.GetHint(req?.PlayerToken, req?.Stance);
    if (!success)
    {
        return Results.BadRequest(new { error, session = session.ToDto(req?.PlayerToken) });
    }

    return Results.Ok(new { success = true, hint, session = session.ToDto(req?.PlayerToken) });
});

app.MapPost("/api/session/{id}/reaction", (string id, ReactionRequest req, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    if (!string.IsNullOrWhiteSpace(req.Emoji))
    {
        session.SendReaction(req.Emoji);
    }

    return Results.Ok(new { success = true });
});

app.MapPost("/api/session/{id}/chat", (string id, ChatRequest req, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    if (!string.IsNullOrWhiteSpace(req.Text))
    {
        session.SendChat(req.Sender ?? "Player", req.Text);
    }

    return Results.Ok(new { success = true });
});

app.MapPost("/api/session/{id}/predict", (string id, PredictionRequest req, SessionManager sm) =>
{
    var session = sm.GetSession(id);
    if (session == null) return Results.NotFound(new { error = "Session not found" });

    if (req.PlayerIndex == 0 || req.PlayerIndex == 1)
    {
        session.AddPrediction(req.PlayerIndex);
    }

    return Results.Ok(new { success = true, p1 = session.Player1Predictions, p2 = session.Player2Predictions });
});

app.MapPost("/api/room/join", (JoinRoomRequest req, SessionManager sm) =>
{
    if (string.IsNullOrWhiteSpace(req.RoomCode))
    {
        return Results.BadRequest(new { error = "Please provide a valid 4-letter room code." });
    }

    var code = req.RoomCode.Trim().ToUpperInvariant();
    var session = sm.GetSessionByRoomCode(code);
    if (session == null)
    {
        return Results.NotFound(new { error = $"Room not found with code '{code}'. Make sure the host has started a 'Wi-Fi Room' on their screen." });
    }

    if (session.JoinRoomAsGuest(req.PlayerName ?? "Guest", out var token))
    {
        sm.NotifyPlayerSessionChanged(req.PlayerName ?? "Guest", session, token);
        return Results.Ok(new
        {
            success = true,
            session = session.ToDto(),
            playerToken = token
        });
    }

    return Results.BadRequest(new { error = "Unable to join room (room may already have two players)." });
});

app.MapGet("/api/player/session", (string? name, SessionManager sm) =>
{
    var match = sm.GetLatestSessionForPlayer(name);
    if (match == null)
    {
        return Results.Ok(new { found = false });
    }

    return Results.Ok(new
    {
        found = true,
        session = match.Value.Session.ToDto(),
        playerToken = match.Value.PlayerToken
    });
});

app.MapGet("/api/player/stream", async (string? name, HttpContext context, SessionManager sm, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(name))
    {
        context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
        return;
    }

    string targetName = name.Trim();
    context.Response.Headers.ContentType = "text/event-stream";
    context.Response.Headers.CacheControl = "no-cache";
    context.Response.Headers.Connection = "keep-alive";

    var writeLock = new SemaphoreSlim(1, 1);
    using var streamCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    var streamCt = streamCts.Token;
    bool streamClosed = false;

    async Task WriteSseAsync(string payload)
    {
        if (streamClosed || streamCt.IsCancellationRequested) return;
        await writeLock.WaitAsync(streamCt);
        try
        {
            if (streamClosed || streamCt.IsCancellationRequested) return;
            await context.Response.WriteAsync(payload, streamCt);
            await context.Response.Body.FlushAsync(streamCt);
        }
        finally
        {
            writeLock.Release();
        }
    }

    async Task SendPlayerSessionAsync(GameSession session, string token)
    {
        try
        {
            var payload = new
            {
                session = session.ToDto(),
                playerToken = token
            };
            var json = JsonSerializer.Serialize(payload, jsonOpts);
            await WriteSseAsync($"event: session\ndata: {json}\n\n");
        }
        catch
        {
            try { streamCts.Cancel(); } catch { }
        }
    }

    Action<string, GameSession, string> handler = (playerName, session, token) =>
    {
        if (string.Equals(playerName.Trim(), targetName, StringComparison.OrdinalIgnoreCase))
        {
            _ = SendPlayerSessionAsync(session, token);
        }
    };

    sm.OnPlayerSessionChanged += handler;

    try
    {
        while (!streamCt.IsCancellationRequested)
        {
            await Task.Delay(15000, streamCt);
            await WriteSseAsync(": ping\n\n");
        }
    }
    catch (OperationCanceledException) { }
    finally
    {
        streamClosed = true;
        sm.OnPlayerSessionChanged -= handler;
    }
});

// Server-Sent Events endpoint for real-time live game state updates
app.MapGet("/api/session/{id}/stream", async (string id, HttpContext context, SessionManager sm, CancellationToken ct) =>
{
    var session = sm.GetSession(id);
    if (session == null)
    {
        context.Response.StatusCode = (int)HttpStatusCode.NotFound;
        return;
    }

    bool isSpectator = context.Request.Query["spectator"] == "true" || context.Request.Query["role"] == "spectator";
    if (isSpectator)
    {
        session.IncrementSpectators();
    }

    context.Response.Headers.ContentType = "text/event-stream";
    context.Response.Headers.CacheControl = "no-cache";
    context.Response.Headers.Connection = "keep-alive";

    var writeLock = new SemaphoreSlim(1, 1);
    using var streamCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    var streamCt = streamCts.Token;
    bool streamClosed = false;

    async Task WriteSseAsync(string payload)
    {
        if (streamClosed || streamCt.IsCancellationRequested) return;
        await writeLock.WaitAsync(streamCt);
        try
        {
            if (streamClosed || streamCt.IsCancellationRequested) return;
            await context.Response.WriteAsync(payload, streamCt);
            await context.Response.Body.FlushAsync(streamCt);
        }
        finally
        {
            writeLock.Release();
        }
    }

    async Task SendStateAsync()
    {
        try
        {
            var dto = session.ToDto();
            var json = JsonSerializer.Serialize(dto, jsonOpts);
            await WriteSseAsync($"data: {json}\n\n");
        }
        catch
        {
            try { streamCts.Cancel(); } catch { }
        }
    }

    async Task SendReactionAsync(string emoji)
    {
        try
        {
            var json = JsonSerializer.Serialize(new { emoji }, jsonOpts);
            await WriteSseAsync($"event: reaction\ndata: {json}\n\n");
        }
        catch
        {
            try { streamCts.Cancel(); } catch { }
        }
    }

    async Task SendChatAsync(string sender, string text)
    {
        try
        {
            var json = JsonSerializer.Serialize(new { sender, text }, jsonOpts);
            await WriteSseAsync($"event: chat\ndata: {json}\n\n");
        }
        catch
        {
            try { streamCts.Cancel(); } catch { }
        }
    }

    async Task SendPredictionAsync(int p1, int p2)
    {
        try
        {
            var json = JsonSerializer.Serialize(new { p1, p2 }, jsonOpts);
            await WriteSseAsync($"event: prediction\ndata: {json}\n\n");
        }
        catch
        {
            try { streamCts.Cancel(); } catch { }
        }
    }

    Action stateHandler = () =>
    {
        _ = SendStateAsync();
    };

    Action<string> reactionHandler = emoji =>
    {
        _ = SendReactionAsync(emoji);
    };

    Action<string, string> chatHandler = (sender, text) =>
    {
        _ = SendChatAsync(sender, text);
    };

    Action<int, int> predictionHandler = (p1, p2) =>
    {
        _ = SendPredictionAsync(p1, p2);
    };

    session.OnStateChanged += stateHandler;
    session.OnReaction += reactionHandler;
    session.OnChat += chatHandler;
    session.OnPrediction += predictionHandler;

    try
    {
        // Send initial state immediately
        await SendStateAsync();

        // Keep-alive loop
        while (!streamCt.IsCancellationRequested)
        {
            await Task.Delay(15000, streamCt);
            await WriteSseAsync(": ping\n\n");
        }
    }
    catch (OperationCanceledException) { }
    finally
    {
        streamClosed = true;
        session.OnStateChanged -= stateHandler;
        session.OnReaction -= reactionHandler;
        session.OnChat -= chatHandler;
        session.OnPrediction -= predictionHandler;
        if (isSpectator)
        {
            session.DecrementSpectators();
        }
    }
});

static string? ResolveAndroidApkPath(string contentRootPath)
{
    var candidates = new[]
    {
        Path.Combine(contentRootPath, "..", "..", "dist", "BoardGame-Android.apk"),
        Path.Combine(contentRootPath, "..", "dist", "BoardGame-Android.apk"),
        Path.Combine(contentRootPath, "dist", "BoardGame-Android.apk"),
        Path.Combine(Directory.GetCurrentDirectory(), "dist", "BoardGame-Android.apk"),
        Path.Combine(AppContext.BaseDirectory, "dist", "BoardGame-Android.apk"),
        Path.Combine(AppContext.BaseDirectory, "..", "..", "dist", "BoardGame-Android.apk"),
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "dist", "BoardGame-Android.apk")
    };

    foreach (var candidate in candidates)
    {
        var fullPath = Path.GetFullPath(candidate);
        if (File.Exists(fullPath))
        {
            return fullPath;
        }
    }

    return null;
}

// Network / Local IP info endpoint
app.MapGet("/api/info", () =>
{
    var ips = new List<string>();
    try
    {
        foreach (var ip in Dns.GetHostAddresses(Dns.GetHostName()))
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
            {
                ips.Add(ip.ToString());
            }
        }
    }
    catch { }

    var apkPath = ResolveAndroidApkPath(app.Environment.ContentRootPath);
    long? apkSizeBytes = apkPath != null ? new FileInfo(apkPath).Length : null;

    return Results.Ok(new
    {
        hostName = Environment.MachineName,
        localIps = ips,
        androidApkAvailable = apkPath != null,
        androidApkSizeBytes = apkSizeBytes
    });
});

app.MapGet("/api/android/apk", () =>
{
    var apkPath = ResolveAndroidApkPath(app.Environment.ContentRootPath);
    if (apkPath == null)
    {
        return Results.NotFound(new { error = "Android APK is not available on this server." });
    }

    return Results.File(
        apkPath,
        contentType: "application/vnd.android.package-archive",
        fileDownloadName: "BoardGame-Android.apk"
    );
});

app.MapFallbackToFile("index.html");

app.Run();
