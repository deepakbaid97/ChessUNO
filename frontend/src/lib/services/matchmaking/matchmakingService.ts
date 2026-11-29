import { getApiBaseUrl } from '../../config/apiConfig';
import type { MatchmakingTicketResponse } from '../../types/game';

export interface EnqueueMatchmakingOptions {
  playerName: string;
  bestOf?: number;
  moveTimeLimitSeconds?: number | null;
  totalTimeLimitSeconds?: number | null;
  seed?: number;
}

/**
 * Dependency Inversion Principle (DIP) & Interface Segregation Principle (ISP):
 * Contract for interacting with the matchmaking queue API.
 */
export interface IMatchmakingClient {
  enqueue(options: EnqueueMatchmakingOptions): Promise<MatchmakingTicketResponse>;
  getStatus(ticketId: string): Promise<MatchmakingTicketResponse>;
  cancel(ticketId: string): Promise<void>;
}

/**
 * Single Responsibility Principle (SRP):
 * Handles HTTP transport for matchmaking queue operations.
 */
export class MatchmakingApiService implements IMatchmakingClient {
  private readonly baseUrl: string;

  constructor(baseUrl?: string) {
    this.baseUrl = baseUrl !== undefined ? baseUrl : getApiBaseUrl();
  }

  async enqueue(options: EnqueueMatchmakingOptions): Promise<MatchmakingTicketResponse> {
    const res = await fetch(`${this.baseUrl}/api/matchmaking/enqueue`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        playerName: options.playerName,
        bestOf: options.bestOf ?? 1,
        moveTimeLimitSeconds: options.moveTimeLimitSeconds ?? null,
        totalTimeLimitSeconds: options.totalTimeLimitSeconds ?? null,
        seed: options.seed
      })
    });

    if (!res.ok) {
      const err = await res.json().catch(() => ({}));
      throw new Error(err.error || `Failed to join matchmaking queue: ${res.statusText}`);
    }

    return res.json();
  }

  async getStatus(ticketId: string): Promise<MatchmakingTicketResponse> {
    const res = await fetch(`${this.baseUrl}/api/matchmaking/status/${ticketId}`);
    if (!res.ok) {
      const err = await res.json().catch(() => ({}));
      throw new Error(err.error || `Failed to check matchmaking status: ${res.statusText}`);
    }
    return res.json();
  }

  async cancel(ticketId: string): Promise<void> {
    const res = await fetch(`${this.baseUrl}/api/matchmaking/cancel/${ticketId}`, {
      method: 'POST'
    });
    if (!res.ok && res.status !== 409) {
      const err = await res.json().catch(() => ({}));
      throw new Error(err.error || `Failed to cancel matchmaking ticket: ${res.statusText}`);
    }
  }
}

export const defaultMatchmakingClient: IMatchmakingClient = new MatchmakingApiService();
