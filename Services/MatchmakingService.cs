using GameBackend.Api.Data;
using GameBackend.Api.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace GameBackend.Api.Services;

public class MatchmakingService
{
    private readonly MongoDbContext _db;
    private readonly MatchmakingOptions _options;
    private readonly ILogger<MatchmakingService> _logger;

    public MatchmakingService(MongoDbContext db, IOptions<MatchmakingOptions> options, ILogger<MatchmakingService> logger)
    {
        _db = db;
        _logger = logger;
        _options = options.Value;
    }

    public async Task<(QueueTicket ticket, bool conflict)> EnqueueAsync(string userId, string mode, string region, int? playersPerMatch, CancellationToken ct = default)
    {
        if (_options.Maps != null && _options.Maps.Length > 0 &&
            !_options.Maps.Contains(mode, StringComparer.Ordinal))
        {
            throw new InvalidOperationException("Unknown map");
        }

        var playersNeeded = playersPerMatch ?? _options.DefaultPlayersPerMatch;
        var existing = await _db.QueueTickets
            .Find(q => q.UserId == userId && q.Mode == mode && q.Region == region && q.State == "queued")
            .FirstOrDefaultAsync(ct);
        if (existing != null)
        {
            return (existing, true);
        }

        var ticket = new QueueTicket
        {
            UserId = userId,
            Mode = mode,
            Region = region,
            PlayersPerMatch = playersNeeded,
            EnqueuedAt = DateTime.UtcNow,
            State = "queued"
        };

        try
        {
            await _db.QueueTickets.InsertOneAsync(ticket, cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            var dup = await _db.QueueTickets
                .Find(q => q.UserId == userId && q.Mode == mode && q.Region == region && q.State == "queued")
                .FirstOrDefaultAsync(ct);
            return (dup ?? ticket, true);
        }

        await TryFormMatchAsync(mode, region, playersNeeded, ct);
        return (ticket, false);
    }

    public async Task<bool> CancelAsync(string userId, CancellationToken ct = default)
    {
        var filter = Builders<QueueTicket>.Filter.Eq(q => q.UserId, userId) &
                     Builders<QueueTicket>.Filter.Eq(q => q.State, "queued");

        var update = Builders<QueueTicket>.Update.Set(q => q.State, "canceled");
        var result = await _db.QueueTickets.FindOneAndUpdateAsync(filter,
            update,
            new FindOneAndUpdateOptions<QueueTicket>
            {
                Sort = Builders<QueueTicket>.Sort.Descending(q => q.EnqueuedAt),
                ReturnDocument = ReturnDocument.After
            }, ct);

        return result != null;
    }

    public async Task<MatchStatusResponse> GetStatusAsync(string userId, CancellationToken ct = default)
    {
        var ticket = await _db.QueueTickets
            .Find(q => q.UserId == userId && (q.State == "queued" || q.State == "matched"))
            .SortByDescending(q => q.EnqueuedAt)
            .FirstOrDefaultAsync(ct);

        if (ticket == null)
        {
            return new MatchStatusResponse { Status = "idle" };
        }

        if (ticket.State == "queued")
        {
            return new MatchStatusResponse
            {
                Status = "queued",
                Queue = new QueueStatus
                {
                    TicketId = ticket.Id,
                    Mode = ticket.Mode,
                    Region = ticket.Region,
                    EnqueuedAt = ticket.EnqueuedAt
                }
            };
        }

        if (ticket.State == "matched" && ticket.MatchId != null)
        {
            var match = await GetMatchAsync(ticket.MatchId, userId, ct);
            if (match != null)
            {
                return new MatchStatusResponse
                {
                    Status = "matched",
                    Match = match
                };
            }
        }

        return new MatchStatusResponse { Status = "idle" };
    }

    public async Task<MatchInfo?> GetMatchAsync(string matchId, string callerUserId, CancellationToken ct = default)
    {
        var match = await _db.Matches.Find(m => m.Id == matchId).FirstOrDefaultAsync(ct);
        if (match == null)
        {
            return null;
        }

        return ToMatchInfo(match, callerUserId);
    }

    public async Task<MatchInfo> PublishRelayCodeAsync(string matchId, string callerUserId, string joinCode, CancellationToken ct = default)
    {
        var match = await _db.Matches.Find(m => m.Id == matchId).FirstOrDefaultAsync(ct);
        if (match == null)
        {
            throw new InvalidOperationException("Match not found");
        }

        var hostId = HostOf(match);
        if (!string.Equals(hostId, callerUserId, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Only the host can publish a join code");
        }

        if (joinCode.Length < 4 || joinCode.Length > 16)
        {
            throw new InvalidOperationException("joinCode is not valid");
        }

        var update = Builders<Match>.Update.Set(m => m.JoinCode, joinCode);
        await _db.Matches.UpdateOneAsync(m => m.Id == matchId, update, cancellationToken: ct);
        match.JoinCode = joinCode;
        return ToMatchInfo(match, callerUserId);
    }

    private static string HostOf(Match match)
    {
        if (!string.IsNullOrEmpty(match.HostUserId))
            return match.HostUserId;
        return match.Players.Count > 0 ? match.Players[0] : string.Empty;
    }

    private static MatchInfo ToMatchInfo(Match match, string callerUserId)
    {
        var hostId = HostOf(match);
        return new MatchInfo
        {
            MatchId = match.Id,
            Mode = match.Mode,
            Region = match.Region,
            Players = match.Players,
            CreatedAt = match.CreatedAt,
            State = match.State,
            HostUserId = hostId,
            JoinCode = match.JoinCode ?? string.Empty,
            IsHost = !match.ServerHosted && string.Equals(hostId, callerUserId, StringComparison.Ordinal)
        };
    }

    public async Task<List<Match>> ListWaitingForServerAsync(CancellationToken ct = default)
    {
        var filter = Builders<Match>.Filter.Eq(m => m.ServerHosted, true) &
                     Builders<Match>.Filter.Eq(m => m.State, "matched") &
                     Builders<Match>.Filter.Or(
                         Builders<Match>.Filter.Eq(m => m.JoinCode, string.Empty),
                         Builders<Match>.Filter.Eq(m => m.JoinCode, null));
        return await _db.Matches.Find(filter).SortBy(m => m.CreatedAt).Limit(8).ToListAsync(ct);
    }

    public async Task<Match> ClaimSessionAsync(string matchId, string joinCode, CancellationToken ct = default)
    {
        if (joinCode.Length < 4 || joinCode.Length > 16)
            throw new InvalidOperationException("joinCode is not valid");

        var filter = Builders<Match>.Filter.Eq(m => m.Id, matchId) &
                     Builders<Match>.Filter.Eq(m => m.ServerHosted, true) &
                     Builders<Match>.Filter.Or(
                         Builders<Match>.Filter.Eq(m => m.JoinCode, string.Empty),
                         Builders<Match>.Filter.Eq(m => m.JoinCode, null));
        var update = Builders<Match>.Update
            .Set(m => m.JoinCode, joinCode)
            .Set(m => m.State, "hosted");
        var claimed = await _db.Matches.FindOneAndUpdateAsync(
            filter,
            update,
            new FindOneAndUpdateOptions<Match> { ReturnDocument = ReturnDocument.After },
            ct);
        if (claimed == null)
            throw new InvalidOperationException("Match is no longer waiting for a server");
        return claimed;
    }

    private async Task TryFormMatchAsync(string mode, string region, int playersPerMatch, CancellationToken ct)
    {
        try
        {
            using var session = await _db.Client.StartSessionAsync(cancellationToken: ct);
            session.StartTransaction();

            var candidateFilter = Builders<QueueTicket>.Filter.Eq(q => q.Mode, mode) &
                                  Builders<QueueTicket>.Filter.Eq(q => q.Region, region) &
                                  Builders<QueueTicket>.Filter.Eq(q => q.PlayersPerMatch, playersPerMatch) &
                                  Builders<QueueTicket>.Filter.Eq(q => q.State, "queued");

            var candidates = await _db.QueueTickets
                .Find(session, candidateFilter)
                .SortBy(q => q.EnqueuedAt)
                .Limit(playersPerMatch)
                .ToListAsync(ct);

            if (candidates.Count < playersPerMatch)
            {
                await session.CommitTransactionAsync(ct);
                return;
            }

            var matchId = Guid.NewGuid().ToString();
            var match = new Match
            {
                Id = matchId,
                Mode = mode,
                Region = region,
                State = "matched",
                CreatedAt = DateTime.UtcNow,
                Players = candidates.Select(c => c.UserId).ToList(),
                HostUserId = string.Empty,
                ServerHosted = true
            };

            await _db.Matches.InsertOneAsync(session, match, cancellationToken: ct);

            var updateFilter = Builders<QueueTicket>.Filter.In(q => q.Id, candidates.Select(c => c.Id)) &
                               Builders<QueueTicket>.Filter.Eq(q => q.State, "queued");

            var update = Builders<QueueTicket>.Update
                .Set(q => q.State, "matched")
                .Set(q => q.MatchId, matchId);

            await _db.QueueTickets.UpdateManyAsync(session, updateFilter, update, cancellationToken: ct);
            await session.CommitTransactionAsync(ct);
        }
        catch (MongoCommandException ex)
        {
            _logger.LogWarning(ex, "MongoDB transaction failed, attempting best-effort match");
            await TryFormMatchWithoutTransactionAsync(mode, region, playersPerMatch, ct);
        }
        catch (NotSupportedException)
        {
            await TryFormMatchWithoutTransactionAsync(mode, region, playersPerMatch, ct);
        }
    }

    private async Task TryFormMatchWithoutTransactionAsync(string mode, string region, int playersPerMatch, CancellationToken ct)
    {
        var filter = Builders<QueueTicket>.Filter.Eq(q => q.Mode, mode) &
                     Builders<QueueTicket>.Filter.Eq(q => q.Region, region) &
                     Builders<QueueTicket>.Filter.Eq(q => q.PlayersPerMatch, playersPerMatch) &
                     Builders<QueueTicket>.Filter.Eq(q => q.State, "queued");

        var candidates = await _db.QueueTickets
            .Find(filter)
            .SortBy(q => q.EnqueuedAt)
            .Limit(playersPerMatch)
            .ToListAsync(ct);

        if (candidates.Count < playersPerMatch)
        {
            return;
        }

        var ids = candidates.Select(c => c.Id).ToArray();
        var atomicFilter = Builders<QueueTicket>.Filter.In(q => q.Id, ids) &
                           Builders<QueueTicket>.Filter.Eq(q => q.State, "queued");

        var matchId = Guid.NewGuid().ToString();
        var update = Builders<QueueTicket>.Update.Set(q => q.State, "matched").Set(q => q.MatchId, matchId);

        var updateResult = await _db.QueueTickets.UpdateManyAsync(atomicFilter, update, cancellationToken: ct);
        if (updateResult.ModifiedCount == playersPerMatch)
        {
            var match = new Match
            {
                Id = matchId,
                Mode = mode,
                Region = region,
                State = "matched",
                CreatedAt = DateTime.UtcNow,
                Players = candidates.Select(c => c.UserId).ToList(),
                HostUserId = string.Empty,
                ServerHosted = true
            };
            await _db.Matches.InsertOneAsync(match, cancellationToken: ct);
        }
    }
}
