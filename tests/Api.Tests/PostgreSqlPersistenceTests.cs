using System;
using System.IO;
using System.Threading.Tasks;
using ChessUno.Core.Domain.Common;
using ChessUno.Core.Domain.Moves;
using ChessUno.Core.Domain.Pieces;
using ChessUno.Core.Sessions;
using ChessUno.Web.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Api.Tests;

public class PostgreSqlPersistenceTests : IAsyncLifetime
{
    private string _adminConnectionString = null!;
    private string _connectionString = null!;
    private string _databaseName = null!;
    private string _runToken = null!;
    private DbContextOptions<ChessUnoDbContext> _options = null!;

    public async Task InitializeAsync()
    {
        if (!TokenHasher.IsInitialized)
        {
            TokenHasher.Initialize("ChessUnoPersistenceTestsKeyMustBe32Bytes!");
        }

        var baseConn = Environment.GetEnvironmentVariable("CHESSUNO_TEST_CONNECTION_STRING");
        var password = Environment.GetEnvironmentVariable("CHESSUNO_TEST_PASSWORD") ??
                       Environment.GetEnvironmentVariable("POSTGRES_PASSWORD") ??
                       "postgres";

        _adminConnectionString = !string.IsNullOrWhiteSpace(baseConn)
            ? new NpgsqlConnectionStringBuilder(baseConn) { Database = "postgres" }.ConnectionString
            : new NpgsqlConnectionStringBuilder
            {
                Host = "localhost",
                Port = 5432,
                Database = "postgres",
                Username = "postgres",
                Password = password,
                IncludeErrorDetail = true
            }.ConnectionString;

        (_connectionString, _databaseName, _runToken) = await PostgreSqlTestDatabaseManager.CreateIsolatedDatabaseAsync(_adminConnectionString);

        _options = new DbContextOptionsBuilder<ChessUnoDbContext>()
            .UseNpgsql(_connectionString)
            .Options;

        await using var db = new ChessUnoDbContext(_options);
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (!string.IsNullOrEmpty(_connectionString))
        {
            await PostgreSqlTestDatabaseManager.DropIsolatedDatabaseAsync(_adminConnectionString, _connectionString, _runToken);
        }
    }

    [Fact]
    public void ValidateTestDatabase_RejectsProductionOrNonTestDatabaseNames()
    {
        var prodConn = "Host=localhost;Port=5432;Database=chessuno;Username=postgres;Password=secret;";
        Assert.Throws<InvalidOperationException>(() => PostgreSqlTestDatabaseManager.ValidateIsolatedDatabaseName(prodConn));

        var anotherNonTest = "Host=localhost;Port=5432;Database=production_db;Username=postgres;Password=secret;";
        Assert.Throws<InvalidOperationException>(() => PostgreSqlTestDatabaseManager.ValidateIsolatedDatabaseName(anotherNonTest));

        var runId = Guid.NewGuid().ToString("N").Substring(0, 12);
        var validTest = $"Host=localhost;Port=5432;Database=chessuno_test_isolated_{runId};Username=postgres;Password=secret;";
        PostgreSqlTestDatabaseManager.ValidateIsolatedDatabaseName(validTest); // Should not throw
    }

    [Fact]
    public async Task CreateSession_PersistsOnlyHashes_AndOmitsRawTokens()
    {
        var repo = new PostgreSqlGameSessionRepository(_options);
        var session = await repo.CreateSessionAsync("Alice", seed: 42);

        Assert.NotNull(session);
        Assert.NotEqual(Guid.Empty, session.GameId);

        // Verify direct from database entity
        await using var db = new ChessUnoDbContext(_options);
        var entity = await db.Sessions.FirstOrDefaultAsync(s => s.GameId == session.GameId);
        Assert.NotNull(entity);
        Assert.Equal(session.InvitationTokenHash, entity.InvitationTokenHash);
        Assert.Equal("WaitingForPlayer", entity.Status.ToString());
        var creator = session.GetCreatorOrFirstPlayer()!;
        if (creator.Color == PlayerColor.White)
        {
            Assert.Equal("Alice", entity.PlayerWhiteName);
            Assert.Equal(creator.TokenHash, entity.PlayerWhiteTokenHash);
        }
        else
        {
            Assert.Equal("Alice", entity.PlayerBlackName);
            Assert.Equal(creator.TokenHash, entity.PlayerBlackTokenHash);
        }

        // Crucial security verification: raw tokens MUST NOT be present in snapshotJson
        Assert.DoesNotContain(session.InvitationToken!, entity.SnapshotJson);
        Assert.DoesNotContain(creator.SecretToken!, entity.SnapshotJson);
    }

    [Fact]
    public async Task JoinSession_PersistsBlackPlayerHash_AndSetsReadyInDatabase()
    {
        var repo = new PostgreSqlGameSessionRepository(_options);
        var session = await repo.CreateSessionAsync("Alice", seed: 42);
        var creator = session.GetCreatorOrFirstPlayer()!;
        var expectedJoinerColor = creator.Color == PlayerColor.White ? PlayerColor.Black : PlayerColor.White;

        var joinResult = await repo.JoinSessionAsync(session.InvitationToken!, "Bob");
        Assert.NotNull(joinResult);

        var (updatedSession, joinedPlayer) = joinResult.Value;
        Assert.Equal("Bob", joinedPlayer.PlayerName);
        Assert.Equal(expectedJoinerColor, joinedPlayer.Color);
        Assert.Equal(SessionStatus.Ready, updatedSession.Status);

        // Verify in database
        await using var db = new ChessUnoDbContext(_options);
        var entity = await db.Sessions.AsNoTracking().FirstOrDefaultAsync(s => s.GameId == session.GameId);
        Assert.NotNull(entity);
        if (expectedJoinerColor == PlayerColor.Black)
        {
            Assert.Equal("Bob", entity.PlayerBlackName);
            Assert.Equal(joinedPlayer.TokenHash, entity.PlayerBlackTokenHash);
        }
        else
        {
            Assert.Equal("Bob", entity.PlayerWhiteName);
            Assert.Equal(joinedPlayer.TokenHash, entity.PlayerWhiteTokenHash);
        }
        Assert.Equal(SessionStatus.Ready, entity.Status);
        Assert.Equal(2, entity.GameRevision);

        // Verify snapshot does not contain Bob's raw secret token
        Assert.DoesNotContain(joinedPlayer.SecretToken!, entity.SnapshotJson);
    }

    [Fact]
    public async Task SessionRecovery_RestoresSessionFromPostgreSql_PreservingAuthorizationWithoutRawTokens()
    {
        var repo1 = new PostgreSqlGameSessionRepository(_options);
        var session = await repo1.CreateSessionAsync("Alice", seed: 42);
        var joinResult = await repo1.JoinSessionAsync(session.InvitationToken!, "Bob");
        var rawWhiteToken = session.PlayerWhite!.SecretToken!;
        var rawBlackToken = session.PlayerBlack!.SecretToken!;

        // Advance state by drawing a card for White
        var drawnCard = session.EngineController.DrawCard(PlayerColor.White);
        Assert.NotNull(drawnCard);
        session.GameRevision++;
        await repo1.UpdateSessionAsync(session);

        // SIMULATE APP RESTART: Create a brand new repository instance with EMPTY in-memory cache
        var repo2 = new PostgreSqlGameSessionRepository(_options);

        // Recover session by GameId
        var recovered = await repo2.GetByIdAsync(session.GameId);
        Assert.NotNull(recovered);
        Assert.Equal(session.GameId, recovered.GameId);
        Assert.Equal(session.GameRevision, recovered.GameRevision);

        // Raw tokens MUST be null on recovered session
        Assert.Null(recovered.PlayerWhite!.SecretToken);
        Assert.Null(recovered.PlayerBlack!.SecretToken);

        // Hashes must match
        Assert.Equal(session.PlayerWhite.TokenHash, recovered.PlayerWhite.TokenHash);
        Assert.Equal(session.PlayerBlack.TokenHash, recovered.PlayerBlack.TokenHash);

        // Authenticators must still succeed
        Assert.True(recovered.AuthenticatePlayer(rawWhiteToken, PlayerColor.White));
        Assert.True(recovered.AuthenticatePlayer(rawBlackToken, PlayerColor.Black));

        // Invalid tokens fail
        Assert.False(recovered.AuthenticatePlayer("invalid-token", PlayerColor.White));
    }

    [Fact]
    public async Task AtomicAction_CommitsStateAndActionRecord_Atomically()
    {
        var repo = new PostgreSqlGameSessionRepository(_options);
        var session = await repo.CreateSessionAsync("Alice", seed: 42);
        await repo.JoinSessionAsync(session.InvitationToken!, "Bob");

        const string actionId = "atomic-action-001";

        // Execute action atomically
        var (success, errorCode, newRev, isReplay) = await repo.ExecuteActionAtomicallyAsync(
            session.GameId,
            actionId,
            "DrawCard",
            PlayerColor.White,
            expectedRevision: 2,
            s =>
            {
                s.EngineController.DrawCard(PlayerColor.White);
                return (true, null);
            }
        );

        Assert.True(success);
        Assert.Null(errorCode);
        Assert.Equal(3, newRev);
        Assert.False(isReplay);

        // Verify both session entity and action entity were committed in PostgreSQL
        await using var db = new ChessUnoDbContext(_options);
        var entity = await db.Sessions.AsNoTracking().FirstOrDefaultAsync(s => s.GameId == session.GameId);
        Assert.NotNull(entity);
        Assert.Equal(3, entity.GameRevision);

        var action = await db.Actions.AsNoTracking().FirstOrDefaultAsync(a => a.GameId == session.GameId && a.ActionId == actionId);
        Assert.NotNull(action);
        Assert.Equal("DrawCard", action.ActionType);

        // Idempotency: Repeating the exact same action returns isReplay: true without incrementing revision
        var replay = await repo.ExecuteActionAtomicallyAsync(
            session.GameId,
            actionId,
            "DrawCard",
            PlayerColor.White,
            expectedRevision: 3,
            s => (true, null)
        );

        Assert.True(replay.Success);
        Assert.True(replay.IsIdempotentReplay);
        Assert.Equal(3, replay.NewRevision);
    }

    [Fact]
    public async Task CrossInstanceConcurrency_DetectsRevisionConflict_AndReloadsAuthoritativeState()
    {
        // Simulate two independent repository instances (representing two distinct server pods)
        var instanceA = new PostgreSqlGameSessionRepository(_options);
        var instanceB = new PostgreSqlGameSessionRepository(_options);

        var sessionA = await instanceA.CreateSessionAsync("Alice", seed: 42);
        await instanceA.JoinSessionAsync(sessionA.InvitationToken!, "Bob");

        // Load into instance B
        var sessionB = await instanceB.GetByIdAsync(sessionA.GameId);
        Assert.NotNull(sessionB);
        Assert.Equal(sessionA.GameRevision, sessionB.GameRevision);

        // Instance A commits an action, moving revision from 2 to 3
        var resultA = await instanceA.ExecuteActionAtomicallyAsync(
            sessionA.GameId,
            "act-inst-a",
            "DrawCard",
            PlayerColor.White,
            expectedRevision: 2,
            s =>
            {
                s.EngineController.DrawCard(PlayerColor.White);
                return (true, null);
            }
        );
        Assert.True(resultA.Success);
        Assert.Equal(3, resultA.NewRevision);

        // Instance B attempts to execute an action with its stale revision (2)
        var resultB = await instanceB.ExecuteActionAtomicallyAsync(
            sessionB.GameId,
            "act-inst-b",
            "DrawCard",
            PlayerColor.White,
            expectedRevision: 2,
            s => (true, null)
        );

        // Must detect revision conflict and reject
        Assert.False(resultB.Success);
        Assert.Equal("CONCURRENCY_CONFLICT", resultB.ErrorCode);

        // Instance B's in-memory session is reloaded with authoritative DB state (revision 3)
        var reloadedB = await instanceB.GetByIdAsync(sessionA.GameId);
        Assert.NotNull(reloadedB);
        Assert.Equal(3, reloadedB.GameRevision);
    }

    [Fact]
    public async Task PostgreSql_GameplaySurvivesRestart_AndAppliesSubsequentActionsWithIdempotency()
    {
        var repo1 = new PostgreSqlGameSessionRepository(_options);
        var session = await repo1.CreateSessionAsync("Alice", seed: 42);
        var joinResult = await repo1.JoinSessionAsync(session.InvitationToken!, "Bob");
        Assert.NotNull(joinResult);

        // Turn 1: White draws card
        var (drawSuccess, _, rev3, _) = await repo1.ExecuteActionAtomicallyAsync(
            session.GameId,
            "white-draw-action",
            "DrawCard",
            PlayerColor.White,
            expectedRevision: 2,
            s =>
            {
                s.EngineController.DrawCard(PlayerColor.White);
                return (true, null);
            }
        );
        Assert.True(drawSuccess);
        Assert.Equal(3, rev3);

        // SIMULATE PROCESS RESTART: Discard repo1 completely, instantiate repo2 with empty memory
        var repo2 = new PostgreSqlGameSessionRepository(_options);

        // Recover session from PostgreSQL
        var recovered = await repo2.GetByIdAsync(session.GameId);
        Assert.NotNull(recovered);
        Assert.Equal(3, recovered.GameRevision);
        Assert.Equal(PlayerColor.White, recovered.EngineController.ActivePlayer);

        // Turn 1 continue: Submit move e2-e4 using repo2 from recovered state
        const string moveActionId = "white-move-e2e4";
        var move = new ChessMove(Square.Parse("e2"), Square.Parse("e4"));
        var (moveSuccess, _, rev4, isReplay1) = await repo2.ExecuteActionAtomicallyAsync(
            recovered.GameId,
            moveActionId,
            "SubmitMove",
            PlayerColor.White,
            expectedRevision: 3,
            s =>
            {
                var res = s.EngineController.SubmitChessMove(PlayerColor.White, move);
                return (res.IsSuccess, res.IsSuccess ? null : "ILLEGAL_MOVE");
            },
            payloadJson: "{\"from\":\"e2\",\"to\":\"e4\"}"
        );

        Assert.True(moveSuccess);
        Assert.False(isReplay1);
        Assert.Equal(4, rev4);

        // Duplicate retry on recovered repository with same actionId
        var (retrySuccess, _, retryRev, isReplay2) = await repo2.ExecuteActionAtomicallyAsync(
            recovered.GameId,
            moveActionId,
            "SubmitMove",
            PlayerColor.White,
            expectedRevision: 3,
            s => (false, "SHOULD_NOT_EXECUTE"),
            payloadJson: "{\"from\":\"e2\",\"to\":\"e4\"}"
        );

        Assert.True(retrySuccess);
        Assert.True(isReplay2);
        Assert.Equal(4, retryRev);

        // Verify direct from database that move is recorded on the board
        await using var db = new ChessUnoDbContext(_options);
        var dbEntity = await db.Sessions.AsNoTracking().FirstOrDefaultAsync(s => s.GameId == session.GameId);
        Assert.NotNull(dbEntity);
        Assert.Equal(4, dbEntity.GameRevision);
        Assert.Contains("/4P3/", dbEntity.BoardFen); // Pawn on e4!
    }
}
