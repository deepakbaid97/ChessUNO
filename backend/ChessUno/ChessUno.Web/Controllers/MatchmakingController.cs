using System;
using System.Threading.Tasks;
using ChessUno.Core.Matchmaking;
using Microsoft.AspNetCore.Mvc;

namespace ChessUno.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MatchmakingController : ControllerBase
{
    private readonly IMatchmakingService _matchmakingService;

    public MatchmakingController(IMatchmakingService matchmakingService)
    {
        _matchmakingService = matchmakingService;
    }

    [HttpPost("enqueue")]
    public async Task<IActionResult> Enqueue([FromBody] EnqueueMatchmakingRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PlayerName))
        {
            return BadRequest(new { error = "Player name is required for matchmaking." });
        }

        var rules = new MatchRulesConfig(
            Series: new SeriesConfig(request.BestOf ?? 1),
            TimeControl: new TimeControlConfig(request.MoveTimeLimitSeconds, request.TotalTimeLimitSeconds),
            CustomSeed: request.Seed
        );

        if (!rules.Series.IsValid)
        {
            return BadRequest(new { error = "BestOf series length must be a positive odd integer (e.g., 1, 3, 5)." });
        }

        var ticket = await _matchmakingService.EnqueueOrMatchAsync(request.PlayerName, rules);
        return Ok(MapTicketDto(ticket));
    }

    [HttpGet("status/{ticketId:guid}")]
    public async Task<IActionResult> GetStatus(Guid ticketId)
    {
        var ticket = await _matchmakingService.GetTicketStatusAsync(ticketId);
        if (ticket == null)
        {
            return NotFound(new { error = "Matchmaking ticket not found." });
        }

        return Ok(MapTicketDto(ticket));
    }

    [HttpPost("cancel/{ticketId:guid}")]
    public async Task<IActionResult> Cancel(Guid ticketId)
    {
        var cancelled = await _matchmakingService.CancelTicketAsync(ticketId);
        if (!cancelled)
        {
            return Conflict(new { error = "Ticket could not be cancelled (already matched, cancelled, or not found)." });
        }

        return Ok(new { ticketId, status = MatchTicketStatus.Cancelled.ToString() });
    }

    private static MatchmakingTicketResponseDto MapTicketDto(MatchTicket ticket)
    {
        return new MatchmakingTicketResponseDto(
            TicketId: ticket.TicketId,
            PlayerName: ticket.PlayerName,
            Status: ticket.Status.ToString(),
            EnqueuedAt: ticket.EnqueuedAt,
            Rules: ticket.RequestedRules,
            MatchResult: ticket.MatchResult
        );
    }
}

public record EnqueueMatchmakingRequest(
    string PlayerName,
    int? BestOf = 1,
    int? MoveTimeLimitSeconds = null,
    int? TotalTimeLimitSeconds = null,
    int? Seed = null
);

public record MatchmakingTicketResponseDto(
    Guid TicketId,
    string PlayerName,
    string Status,
    DateTimeOffset EnqueuedAt,
    MatchRulesConfig Rules,
    MatchedPlayerCredentials? MatchResult
);
