using GameBackend.Api.Data;
using GameBackend.Api.Models;
using GameBackend.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GameBackend.Api.Endpoints;

public static class DedicatedServerEndpoints
{
    public static void MapDedicatedServerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/server");
        group.MapGet("/matches/pending", PendingAsync);
        group.MapPost("/matches/{matchId}/session", ClaimAsync);
        group.MapGet("/rules", RulesAsync);
        group.MapGet("/maps", MapsAsync);
    }

    static bool Authorized(string apiKey, DedicatedServerOptions options)
    {
        return !string.IsNullOrWhiteSpace(options.ApiKey) &&
               !string.IsNullOrWhiteSpace(apiKey) &&
               apiKey == options.ApiKey;
    }

    static async Task<IResult> PendingAsync(
        [FromHeader(Name = "X-Server-Key")] string apiKey,
        MatchmakingService matchmakingService,
        IOptions<DedicatedServerOptions> options,
        CancellationToken ct)
    {
        if (!Authorized(apiKey, options.Value))
            return Results.Unauthorized();

        var waiting = await matchmakingService.ListWaitingForServerAsync(ct);
        return ApiResults.Ok(waiting.Select(match => new
        {
            matchId = match.Id,
            mode = match.Mode,
            region = match.Region,
            players = match.Players
        }));
    }

    static async Task<IResult> ClaimAsync(
        string matchId,
        [FromHeader(Name = "X-Server-Key")] string apiKey,
        [FromBody] PublishRelayRequest request,
        MatchmakingService matchmakingService,
        IOptions<DedicatedServerOptions> options,
        CancellationToken ct)
    {
        if (!Authorized(apiKey, options.Value))
            return Results.Unauthorized();
        if (request is null || string.IsNullOrWhiteSpace(request.JoinCode))
            return ApiResults.Error("joinCode is required", StatusCodes.Status400BadRequest);

        try
        {
            var match = await matchmakingService.ClaimSessionAsync(matchId, request.JoinCode.Trim(), ct);
            return ApiResults.Ok(new
            {
                matchId = match.Id,
                mode = match.Mode,
                region = match.Region,
                joinCode = match.JoinCode,
                players = match.Players
            });
        }
        catch (InvalidOperationException ex)
        {
            return ApiResults.Error(ex.Message, StatusCodes.Status409Conflict);
        }
    }

    static IResult RulesAsync(
        [FromHeader(Name = "X-Server-Key")] string apiKey,
        IOptions<DedicatedServerOptions> options)
    {
        if (!Authorized(apiKey, options.Value))
            return Results.Unauthorized();
        return ApiResults.Ok(EnemyRules.All);
    }

    static IResult MapsAsync(
        [FromHeader(Name = "X-Server-Key")] string apiKey,
        IOptions<DedicatedServerOptions> options,
        IOptions<MatchmakingOptions> matchmaking)
    {
        if (!Authorized(apiKey, options.Value))
            return Results.Unauthorized();
        return ApiResults.Ok(matchmaking.Value.Maps ?? Array.Empty<string>());
    }
}
