using System;
using System.Threading.Tasks;
using ChessUno.Core.Matchmaking;
using ChessUno.Web.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace ChessUno.Web.Services;

/// <summary>
/// Adapter implementing IMatchmakingNotifier via SignalR IHubContext&lt;GameHub&gt;.
/// Follows Dependency Inversion Principle (DIP) so ChessUno.Core remains decoupled from SignalR.
/// </summary>
public class SignalRMatchmakingNotifier : IMatchmakingNotifier
{
    private readonly IHubContext<GameHub> _hubContext;

    public SignalRMatchmakingNotifier(IHubContext<GameHub> hubContext)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
    }

    public async Task NotifyMatchFoundAsync(Guid ticketId, MatchedPlayerCredentials credentials)
    {
        var groupName = GameHub.GetMatchmakingTicketGroupName(ticketId);
        await _hubContext.Clients.Group(groupName).SendAsync("MatchFound", new
        {
            TicketId = ticketId,
            GameId = credentials.GameId,
            InvitationToken = credentials.InvitationToken,
            PlayerId = credentials.PlayerId,
            PlayerToken = credentials.PlayerToken,
            AssignedColor = credentials.AssignedColor,
            OpponentName = credentials.OpponentName,
            Rules = credentials.Rules
        });
    }
}
