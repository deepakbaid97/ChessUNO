using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace ChessUno.Core.Matchmaking;

/// <summary>
/// Single Responsibility Principle (SRP):
/// Manages the storage, retrieval, and atomic pairing of matchmaking tickets in the queue.
/// </summary>
public interface IMatchmakingQueue
{
    /// <summary>
    /// Atomically searches for a compatible waiting ticket using the provided strategy.
    /// If found, transitions both tickets to Matched and returns the waiting ticket;
    /// otherwise, enqueues the incoming ticket and returns null.
    /// </summary>
    MatchTicket? TryDequeueCompatibleOrEnqueue(MatchTicket incomingTicket, IMatchmakingStrategy strategy);

    MatchTicket? GetTicket(Guid ticketId);

    bool TryCancelTicket(Guid ticketId);

    int GetQueuedCount();
}

public class InMemoryMatchmakingQueue : IMatchmakingQueue
{
    private readonly object _syncLock = new();
    private readonly List<Guid> _orderedQueue = new();
    private readonly ConcurrentDictionary<Guid, MatchTicket> _ticketsById = new();

    public MatchTicket? TryDequeueCompatibleOrEnqueue(MatchTicket incomingTicket, IMatchmakingStrategy strategy)
    {
        if (incomingTicket == null) throw new ArgumentNullException(nameof(incomingTicket));
        if (strategy == null) throw new ArgumentNullException(nameof(strategy));

        lock (_syncLock)
        {
            _ticketsById[incomingTicket.TicketId] = incomingTicket;

            for (int i = 0; i < _orderedQueue.Count; i++)
            {
                var candidateId = _orderedQueue[i];
                if (!_ticketsById.TryGetValue(candidateId, out var candidate))
                {
                    _orderedQueue.RemoveAt(i);
                    i--;
                    continue;
                }

                if (candidate.Status != MatchTicketStatus.Queued)
                {
                    _orderedQueue.RemoveAt(i);
                    i--;
                    continue;
                }

                if (strategy.AreCompatible(candidate, incomingTicket))
                {
                    _orderedQueue.RemoveAt(i);
                    candidate.Status = MatchTicketStatus.Matched;
                    incomingTicket.Status = MatchTicketStatus.Matched;
                    return candidate;
                }
            }

            incomingTicket.Status = MatchTicketStatus.Queued;
            _orderedQueue.Add(incomingTicket.TicketId);
            return null;
        }
    }

    public MatchTicket? GetTicket(Guid ticketId)
    {
        _ticketsById.TryGetValue(ticketId, out var ticket);
        return ticket;
    }

    public bool TryCancelTicket(Guid ticketId)
    {
        lock (_syncLock)
        {
            if (!_ticketsById.TryGetValue(ticketId, out var ticket))
            {
                return false;
            }

            if (ticket.Status != MatchTicketStatus.Queued)
            {
                return false;
            }

            ticket.Status = MatchTicketStatus.Cancelled;
            _orderedQueue.Remove(ticketId);
            return true;
        }
    }

    public int GetQueuedCount()
    {
        lock (_syncLock)
        {
            return _orderedQueue.Count(id =>
                _ticketsById.TryGetValue(id, out var t) && t.Status == MatchTicketStatus.Queued);
        }
    }
}
