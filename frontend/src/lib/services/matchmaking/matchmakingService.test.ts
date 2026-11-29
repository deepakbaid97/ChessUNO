import { describe, it, expect, vi, beforeEach } from 'vitest';
import { MatchmakingApiService } from './matchmakingService';

describe('MatchmakingApiService', () => {
  beforeEach(() => {
    vi.restoreAllMocks();
  });

  it('enqueues a player with rules config and returns ticket response', async () => {
    const mockResponse = {
      ticketId: 'ticket-1',
      playerName: 'Alice',
      status: 'Queued',
      enqueuedAt: '2026-11-29T10:00:00Z',
      rules: {
        series: { bestOf: 3 },
        timeControl: { moveTimeLimitSeconds: 30, totalTimeLimitSeconds: null }
      }
    };

    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue({
      ok: true,
      json: async () => mockResponse
    } as any);

    const service = new MatchmakingApiService('http://localhost:5000');
    const result = await service.enqueue({
      playerName: 'Alice',
      bestOf: 3,
      moveTimeLimitSeconds: 30
    });

    expect(fetchMock).toHaveBeenCalledWith(
      'http://localhost:5000/api/matchmaking/enqueue',
      expect.objectContaining({
        method: 'POST',
        headers: { 'Content-Type': 'application/json' }
      })
    );
    expect(result).toEqual(mockResponse);
  });

  it('checks ticket status and cancels ticket cleanly', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({ ticketId: 'ticket-1', status: 'Cancelled' })
    } as any);

    const service = new MatchmakingApiService('http://localhost:5000');
    await service.getStatus('ticket-1');
    await service.cancel('ticket-1');

    expect(fetchMock).toHaveBeenCalledWith('http://localhost:5000/api/matchmaking/status/ticket-1');
    expect(fetchMock).toHaveBeenCalledWith('http://localhost:5000/api/matchmaking/cancel/ticket-1', {
      method: 'POST'
    });
  });
});
