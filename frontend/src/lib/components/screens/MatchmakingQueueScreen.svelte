<script lang="ts">
  import { createEventDispatcher, onMount, onDestroy } from 'svelte';

  export let playerName: string = 'Challenger';
  export let ticketId: string = '';
  export let bestOf: number = 1;
  export let moveTimeLimitSeconds: number | null = null;
  export let statusText: string = 'Searching for an available opponent...';

  const dispatch = createEventDispatcher<{
    cancel: void;
  }>();

  let elapsedSeconds = 0;
  let timer: ReturnType<typeof setInterval> | null = null;

  onMount(() => {
    timer = setInterval(() => {
      elapsedSeconds += 1;
    }, 1000);
  });

  onDestroy(() => {
    if (timer) {
      clearInterval(timer);
      timer = null;
    }
  });

  $: formattedElapsed = `${Math.floor(elapsedSeconds / 60)}:${String(elapsedSeconds % 60).padStart(2, '0')}`;
</script>

<div class="matchmaking-screen" data-testid="matchmaking-screen">
  <div class="matchmaking-card panel">
    <div class="pulse-ring">
      <div class="spinner"></div>
    </div>

    <span class="queue-tag">Quick Play • Auto-Match</span>
    <h2>Finding Opponent</h2>
    <p class="subtitle">We are pairing you with the next available player matching your game rules.</p>

    <div class="queue-info">
      <div class="info-row">
        <span>Player</span>
        <strong>{playerName}</strong>
      </div>
      <div class="info-row">
        <span>Match Format</span>
        <strong class="format-badge">
          {bestOf > 1 ? `Best of ${bestOf} Series` : 'Standard Single Game'}
        </strong>
      </div>
      <div class="info-row">
        <span>Move Timer</span>
        <strong>{moveTimeLimitSeconds ? `${moveTimeLimitSeconds}s per move` : 'Untimed'}</strong>
      </div>
      <div class="info-row">
        <span>Time in Queue</span>
        <code class="timer-code" data-testid="queue-elapsed-time">{formattedElapsed}</code>
      </div>
      {#if ticketId}
        <div class="info-row">
          <span>Queue Ticket</span>
          <code class="ticket-code">{ticketId.slice(0, 8)}</code>
        </div>
      {/if}
    </div>

    <div class="progress-bar-container">
      <div class="connection-status">
        <span class="status-dot pulsing"></span>
        <span class="status-text" data-testid="matchmaking-status-text">{statusText}</span>
      </div>
      <p class="auto-hint">The match will start automatically as soon as another player joins the queue.</p>
    </div>

    <div class="cancel-area">
      <button
        class="btn btn-secondary btn-sm"
        on:click={() => dispatch('cancel')}
        data-testid="btn-cancel-matchmaking"
      >
        Leave Queue &amp; Return to Lobby
      </button>
    </div>
  </div>
</div>

<style>
  .matchmaking-screen {
    max-width: 540px;
    margin: 24px auto;
    width: 100%;
  }

  .matchmaking-card {
    text-align: center;
    padding: 28px 24px;
  }

  .pulse-ring {
    display: flex;
    justify-content: center;
    margin-bottom: 14px;
  }

  .spinner {
    width: 38px;
    height: 38px;
    border: 3px solid rgba(16, 185, 129, 0.2);
    border-top-color: var(--accent-green);
    border-radius: 50%;
    animation: spin 1s linear infinite;
  }

  .queue-tag {
    display: inline-block;
    font-size: 0.65rem;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.06em;
    color: var(--accent-green);
    background-color: rgba(16, 185, 129, 0.12);
    border: 1px solid rgba(16, 185, 129, 0.3);
    padding: 2px 8px;
    border-radius: 4px;
    margin-bottom: 8px;
    font-family: var(--font-mono);
  }

  h2 {
    font-size: 1.45rem;
    font-weight: 800;
    color: var(--text-main);
    margin-bottom: 6px;
  }

  .subtitle {
    font-size: 0.88rem;
    color: var(--text-muted);
    margin-bottom: 20px;
    line-height: 1.4;
  }

  .queue-info {
    background-color: var(--bg-primary);
    border: 1px solid var(--border-color);
    border-radius: 6px;
    padding: 14px 16px;
    display: flex;
    flex-direction: column;
    gap: 8px;
    text-align: left;
    margin-bottom: 20px;
  }

  .info-row {
    display: flex;
    justify-content: space-between;
    align-items: center;
    font-size: 0.84rem;
  }

  .info-row span {
    color: var(--text-muted);
  }

  .format-badge {
    padding: 2px 7px;
    border-radius: 4px;
    font-size: 0.75rem;
    font-family: var(--font-mono);
    background-color: rgba(245, 158, 11, 0.14);
    color: var(--accent-gold);
  }

  .timer-code,
  .ticket-code {
    font-family: var(--font-mono);
    font-size: 0.8rem;
    color: var(--accent-blue);
  }

  .progress-bar-container {
    margin-bottom: 18px;
  }

  .connection-status {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    background-color: rgba(16, 185, 129, 0.1);
    border: 1px solid rgba(16, 185, 129, 0.3);
    padding: 5px 12px;
    border-radius: 4px;
    font-size: 0.8rem;
    color: var(--accent-green);
    font-weight: 600;
    margin-bottom: 6px;
  }

  .status-dot {
    width: 7px;
    height: 7px;
    border-radius: 50%;
    background-color: var(--accent-green);
  }

  .pulsing {
    animation: dotPulse 1.2s infinite alternate;
  }

  .auto-hint {
    font-size: 0.78rem;
    color: var(--text-dim);
  }

  .cancel-area {
    margin-top: 8px;
  }

  .btn-sm {
    padding: 7px 14px;
    font-size: 0.8rem;
  }

  @keyframes spin {
    to { transform: rotate(360deg); }
  }

  @keyframes dotPulse {
    from { opacity: 0.4; }
    to { opacity: 1; }
  }
</style>
