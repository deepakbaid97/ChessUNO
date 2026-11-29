using System;
using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using ChessUno.Core.Matchmaking;
using ChessUno.Core.Sessions;
using ChessUno.Web.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Api.Tests;

public class MatchmakingTests
{
    public MatchmakingTests()
    {
        if (!TokenHasher.IsInitialized)
        {
            TokenHasher.Initialize("ChessUnoDevTestHmacKeyMustBe32BytesMin!");
        }
    }

    [Fact]
    public async Task MatchmakingService_PairsTwoCompatiblePlayers_IntoReadyGameSession()
    {
        var repo = new InMemoryGameSessionRepository();
        var queue = new InMemoryMatchmakingQueue();
        var strategy = new ExactRulesMatchStrategy();
        var service = new MatchmakingService(queue, strategy, repo);

        // Player 1 enters queue
        var ticket1 = await service.EnqueueOrMatchAsync("Alice");
        Assert.Equal(MatchTicketStatus.Queued, ticket1.Status);
        Assert.Null(ticket1.MatchResult);
        Assert.Equal(1, queue.GetQueuedCount());

        // Player 2 enters queue with matching rules
        var ticket2 = await service.EnqueueOrMatchAsync("Bob");
        Assert.Equal(MatchTicketStatus.Matched, ticket2.Status);
        Assert.NotNull(ticket2.MatchResult);
        Assert.Equal(0, queue.GetQueuedCount());

        // Both tickets now reference the same ready game session with opposite colors
        var updatedTicket1 = await service.GetTicketStatusAsync(ticket1.TicketId);
        Assert.NotNull(updatedTicket1);
        Assert.Equal(MatchTicketStatus.Matched, updatedTicket1!.Status);
        Assert.NotNull(updatedTicket1.MatchResult);

        Assert.Equal(updatedTicket1.MatchResult!.GameId, ticket2.MatchResult!.GameId);
        Assert.NotEqual(updatedTicket1.MatchResult.AssignedColor, ticket2.MatchResult.AssignedColor);
        Assert.Contains(updatedTicket1.MatchResult.AssignedColor, new[] { "White", "Black" });
        Assert.Contains(ticket2.MatchResult.AssignedColor, new[] { "White", "Black" });
        Assert.Equal("Bob", updatedTicket1.MatchResult.OpponentName);
        Assert.Equal("Alice", ticket2.MatchResult.OpponentName);

        var gameSession = await repo.GetByIdAsync(ticket2.MatchResult.GameId);
        Assert.NotNull(gameSession);
        Assert.Equal(SessionStatus.Ready, gameSession!.Status);

        var p1Color = Enum.Parse<ChessUno.Core.Domain.Common.PlayerColor>(updatedTicket1.MatchResult.AssignedColor);
        var p2Color = Enum.Parse<ChessUno.Core.Domain.Common.PlayerColor>(ticket2.MatchResult.AssignedColor);
        Assert.True(gameSession.AuthenticatePlayer(updatedTicket1.MatchResult.PlayerToken, p1Color));
        Assert.True(gameSession.AuthenticatePlayer(ticket2.MatchResult.PlayerToken, p2Color));
    }

    [Fact]
    public async Task ExactRulesMatchStrategy_SeparatesIncompatibleFutureRules_LikeSeriesAndMoveTimers()
    {
        var repo = new InMemoryGameSessionRepository();
        var queue = new InMemoryMatchmakingQueue();
        var strategy = new ExactRulesMatchStrategy();
        var service = new MatchmakingService(queue, strategy, repo);

        var bestOf3Rules = new MatchRulesConfig(new SeriesConfig(3), new TimeControlConfig(30));
        var singleUntimedRules = MatchRulesConfig.Default;

        // Player A wants Best of 3 with 30s move timer
        var ticketA = await service.EnqueueOrMatchAsync("Alice_Bo3", bestOf3Rules);
        Assert.Equal(MatchTicketStatus.Queued, ticketA.Status);

        // Player B wants Single Game untimed -> should NOT match with Player A
        var ticketB = await service.EnqueueOrMatchAsync("Bob_Single", singleUntimedRules);
        Assert.Equal(MatchTicketStatus.Queued, ticketB.Status);
        Assert.Equal(2, queue.GetQueuedCount());

        // Player C wants Best of 3 with 30s move timer -> SHOULD match with Player A!
        var ticketC = await service.EnqueueOrMatchAsync("Charlie_Bo3", bestOf3Rules);
        Assert.Equal(MatchTicketStatus.Matched, ticketC.Status);
        Assert.Equal("Alice_Bo3", ticketC.MatchResult!.OpponentName);
        Assert.Equal(1, queue.GetQueuedCount()); // Only Bob remains queued
    }

    [Fact]
    public async Task CancelTicket_RemovesPlayerFromQueue_SoNextPlayerDoesNotMatchThem()
    {
        var repo = new InMemoryGameSessionRepository();
        var queue = new InMemoryMatchmakingQueue();
        var strategy = new ExactRulesMatchStrategy();
        var service = new MatchmakingService(queue, strategy, repo);

        var ticket1 = await service.EnqueueOrMatchAsync("Alice");
        var cancelled = await service.CancelTicketAsync(ticket1.TicketId);
        Assert.True(cancelled);
        Assert.Equal(0, queue.GetQueuedCount());

        var ticket2 = await service.EnqueueOrMatchAsync("Bob");
        Assert.Equal(MatchTicketStatus.Queued, ticket2.Status);
    }

    [Fact]
    public async Task MatchmakingApiEndpoints_EnqueueStatusAndPair_Success()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton<IGameSessionRepository, InMemoryGameSessionRepository>();
                    services.AddSingleton<IMatchmakingQueue, InMemoryMatchmakingQueue>();
                    services.AddSingleton<IMatchmakingStrategy, ExactRulesMatchStrategy>();
                    services.AddSingleton<IMatchmakingService, MatchmakingService>();
                });
            });

        var client = factory.CreateClient();

        // 1. Player 1 enqueues
        var res1 = await client.PostAsJsonAsync("/api/matchmaking/enqueue", new EnqueueMatchmakingRequest("PlayerOne"));
        Assert.Equal(HttpStatusCode.OK, res1.StatusCode);
        var dto1 = await res1.Content.ReadFromJsonAsync<MatchmakingTicketResponseDto>();
        Assert.NotNull(dto1);
        Assert.Equal("Queued", dto1!.Status);

        // 2. Player 2 enqueues -> pairs immediately
        var res2 = await client.PostAsJsonAsync("/api/matchmaking/enqueue", new EnqueueMatchmakingRequest("PlayerTwo"));
        Assert.Equal(HttpStatusCode.OK, res2.StatusCode);
        var dto2 = await res2.Content.ReadFromJsonAsync<MatchmakingTicketResponseDto>();
        Assert.NotNull(dto2);
        Assert.Equal("Matched", dto2!.Status);
        Assert.NotNull(dto2.MatchResult);
        Assert.Contains(dto2.MatchResult!.AssignedColor, new[] { "White", "Black" });

        // 3. Player 1 checks status -> sees Matched with opposite color
        var statusRes1 = await client.GetAsync($"/api/matchmaking/status/{dto1.TicketId}");
        Assert.Equal(HttpStatusCode.OK, statusRes1.StatusCode);
        var statusDto1 = await statusRes1.Content.ReadFromJsonAsync<MatchmakingTicketResponseDto>();
        Assert.NotNull(statusDto1);
        Assert.Equal("Matched", statusDto1!.Status);
        Assert.NotEqual(dto2.MatchResult.AssignedColor, statusDto1.MatchResult!.AssignedColor);
        Assert.Equal(dto2.MatchResult.GameId, statusDto1.MatchResult.GameId);
    }
}
