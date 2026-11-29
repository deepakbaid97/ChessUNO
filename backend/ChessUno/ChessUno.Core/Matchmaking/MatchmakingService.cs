using System;
using System.Threading.Tasks;
using ChessUno.Core.Sessions;

namespace ChessUno.Core.Matchmaking;

/// <summary>
/// Interface Segregation Principle (ISP) &amp; Dependency Inversion Principle (DIP):
/// Allows ChessUno.Core to notify waiting players when a match is found without depending on SignalR.
/// </summary>
public interface IMatchmakingNotifier
{
    Task NotifyMatchFoundAsync(Guid ticketId, MatchedPlayerCredentials credentials);
}

public class NullMatchmakingNotifier : IMatchmakingNotifier
{
    public static readonly NullMatchmakingNotifier Instance = new();
    public Task NotifyMatchFoundAsync(Guid ticketId, MatchedPlayerCredentials credentials) => Task.CompletedTask;
}

public interface IMatchmakingService
{
    Task<MatchTicket> EnqueueOrMatchAsync(string playerName, MatchRulesConfig? rules = null);
    Task<MatchTicket?> GetTicketStatusAsync(Guid ticketId);
    Task<bool> CancelTicketAsync(Guid ticketId);
}

/// <summary>
/// Single Responsibility Principle (SRP) &amp; Dependency Inversion Principle (DIP):
/// Coordinates matchmaking queue, rule compatibility strategy, game session provisioning, and player notification.
/// </summary>
public class MatchmakingService : IMatchmakingService
{
    private readonly IMatchmakingQueue _queue;
    private readonly IMatchmakingStrategy _strategy;
    private readonly IGameSessionRepository _sessionRepository;
    private readonly IMatchmakingNotifier _notifier;

    public MatchmakingService(
        IMatchmakingQueue queue,
        IMatchmakingStrategy strategy,
        IGameSessionRepository sessionRepository,
        IMatchmakingNotifier? notifier = null)
    {
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
        _sessionRepository = sessionRepository ?? throw new ArgumentNullException(nameof(sessionRepository));
        _notifier = notifier ?? NullMatchmakingNotifier.Instance;
    }

    public async Task<MatchTicket> EnqueueOrMatchAsync(string playerName, MatchRulesConfig? rules = null)
    {
        var effectiveRules = rules ?? MatchRulesConfig.Default;
        var incomingTicket = new MatchTicket(Guid.NewGuid(), playerName, effectiveRules);

        var waitingTicket = _queue.TryDequeueCompatibleOrEnqueue(incomingTicket, _strategy);
        if (waitingTicket == null)
        {
            // No compatible waiting player yet; incomingTicket remains Queued
            return incomingTicket;
        }

        // Compatible waiting player found! Provision an authoritative GameSession
        var seed = effectiveRules.CustomSeed ?? waitingTicket.RequestedRules.CustomSeed;
        var session = await _sessionRepository.CreateSessionAsync(waitingTicket.PlayerName, seed);
        var rawInviteToken = session.InvitationToken ?? string.Empty;

        var joinResult = await _sessionRepository.JoinSessionAsync(rawInviteToken, incomingTicket.PlayerName);
        if (joinResult == null)
        {
            throw new InvalidOperationException("Failed to pair players into matched game session.");
        }

        var (joinedSession, blackPlayer) = joinResult.Value;
        var whitePlayer = joinedSession.PlayerWhite!;

        var whiteCredentials = new MatchedPlayerCredentials(
            GameId: joinedSession.GameId,
            InvitationToken: rawInviteToken,
            PlayerId: whitePlayer.PlayerId.ToString(),
            PlayerToken: whitePlayer.SecretToken ?? string.Empty,
            AssignedColor: whitePlayer.Color.ToString(),
            OpponentName: blackPlayer.PlayerName,
            Rules: effectiveRules
        );

        var blackCredentials = new MatchedPlayerCredentials(
            GameId: joinedSession.GameId,
            InvitationToken: rawInviteToken,
            PlayerId: blackPlayer.PlayerId.ToString(),
            PlayerToken: blackPlayer.SecretToken ?? string.Empty,
            AssignedColor: blackPlayer.Color.ToString(),
            OpponentName: whitePlayer.PlayerName,
            Rules: effectiveRules
        );

        waitingTicket.MatchResult = whiteCredentials;
        incomingTicket.MatchResult = blackCredentials;

        // Notify both tickets asynchronously via IMatchmakingNotifier (e.g. SignalR group)
        await _notifier.NotifyMatchFoundAsync(waitingTicket.TicketId, whiteCredentials);
        await _notifier.NotifyMatchFoundAsync(incomingTicket.TicketId, blackCredentials);

        return incomingTicket;
    }

    public Task<MatchTicket?> GetTicketStatusAsync(Guid ticketId)
    {
        return Task.FromResult(_queue.GetTicket(ticketId));
    }

    public Task<bool> CancelTicketAsync(Guid ticketId)
    {
        return Task.FromResult(_queue.TryCancelTicket(ticketId));
    }
}
