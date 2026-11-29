using System;

namespace ChessUno.Core.Matchmaking;

/// <summary>
/// Configuration for multi-game series (e.g. Single Game = 1, Best of 3 = 3, Best of 5 = 5).
/// Open for future expansion without breaking existing contracts.
/// </summary>
public record SeriesConfig(int BestOf = 1)
{
    public bool IsValid => BestOf >= 1 && BestOf % 2 == 1;
}

/// <summary>
/// Configuration for turn/move time controls (e.g. 30s per move, or untimed if null).
/// </summary>
public record TimeControlConfig(
    int? MoveTimeLimitSeconds = null,
    int? TotalTimeLimitSeconds = null
)
{
    public bool IsUntimed => !MoveTimeLimitSeconds.HasValue && !TotalTimeLimitSeconds.HasValue;
}

/// <summary>
/// Immutable value object encapsulating match rule preferences for game creation and matchmaking.
/// Follows the Open/Closed Principle (OCP) so new game modes and rule dimensions can be added seamlessly.
/// </summary>
public record MatchRulesConfig(
    SeriesConfig Series,
    TimeControlConfig TimeControl,
    int? CustomSeed = null
)
{
    public static MatchRulesConfig Default => new(
        new SeriesConfig(1),
        new TimeControlConfig(null, null),
        null
    );
}

public enum MatchTicketStatus
{
    Queued,
    Matched,
    Cancelled,
    Expired
}

public record MatchedPlayerCredentials(
    Guid GameId,
    string InvitationToken,
    string PlayerId,
    string PlayerToken,
    string AssignedColor,
    string OpponentName,
    MatchRulesConfig Rules
);

public class MatchTicket
{
    public Guid TicketId { get; init; }
    public string PlayerName { get; init; }
    public MatchRulesConfig RequestedRules { get; init; }
    public DateTimeOffset EnqueuedAt { get; init; }
    public MatchTicketStatus Status { get; set; }
    public MatchedPlayerCredentials? MatchResult { get; set; }

    public MatchTicket(Guid ticketId, string playerName, MatchRulesConfig? requestedRules = null)
    {
        TicketId = ticketId;
        PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Challenger" : playerName.Trim();
        RequestedRules = requestedRules ?? MatchRulesConfig.Default;
        EnqueuedAt = DateTimeOffset.UtcNow;
        Status = MatchTicketStatus.Queued;
    }
}
