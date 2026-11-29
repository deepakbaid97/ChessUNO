using System;

namespace ChessUno.Core.Matchmaking;

/// <summary>
/// Open/Closed Principle (OCP) &amp; Strategy Pattern:
/// Defines how two matchmaking tickets are evaluated for compatibility.
/// New rule dimensions (Series of 3/5, move time limits, ELO brackets) can be added
/// by composing or implementing new strategies without modifying MatchmakingService.
/// </summary>
public interface IMatchmakingStrategy
{
    bool AreCompatible(MatchTicket waitingTicket, MatchTicket incomingTicket);
}

/// <summary>
/// Matches two players whose requested MatchRulesConfig (Series BestOf &amp; MoveTimeLimitSeconds)
/// are identical.
/// </summary>
public class ExactRulesMatchStrategy : IMatchmakingStrategy
{
    public bool AreCompatible(MatchTicket waitingTicket, MatchTicket incomingTicket)
    {
        if (waitingTicket == null || incomingTicket == null) return false;
        if (waitingTicket.TicketId == incomingTicket.TicketId) return false;
        if (waitingTicket.Status != MatchTicketStatus.Queued || incomingTicket.Status != MatchTicketStatus.Queued)
        {
            return false;
        }

        var wRules = waitingTicket.RequestedRules ?? MatchRulesConfig.Default;
        var iRules = incomingTicket.RequestedRules ?? MatchRulesConfig.Default;

        bool sameSeries = (wRules.Series?.BestOf ?? 1) == (iRules.Series?.BestOf ?? 1);
        bool sameMoveTimer = wRules.TimeControl?.MoveTimeLimitSeconds == iRules.TimeControl?.MoveTimeLimitSeconds;
        bool sameTotalTimer = wRules.TimeControl?.TotalTimeLimitSeconds == iRules.TimeControl?.TotalTimeLimitSeconds;

        return sameSeries && sameMoveTimer && sameTotalTimer;
    }
}
