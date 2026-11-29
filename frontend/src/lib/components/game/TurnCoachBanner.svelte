<script lang="ts">
  import type { CoachGuide } from '../../utils/coachGuide';
  import type { TurnPhase } from '../../types/game';

  export let coachGuide: CoachGuide;
  export let inCheck: boolean = false;
  export let isGameOver: boolean = false;
  export let activeCardName: string | undefined = undefined;
  export let isMyTurn: boolean = false;
  export let turnPhase: TurnPhase = 'DrawPhase';
  export let remainingMoves: number = 0;
  export let remainingRevivals: number = 0;
  export let canSwap: boolean = false;

  $: activeStepIndex = !isMyTurn
    ? 0
    : turnPhase === 'DrawPhase'
      ? 1
      : turnPhase === 'AwaitingChoice'
        ? 2
        : remainingMoves > 0 || remainingRevivals > 0 || canSwap
          ? 2
          : 3;

  $: movePips = Array.from({ length: Math.min(Math.max(remainingMoves, 0), 6) }, (_, i) => i);
  $: revivalPips = Array.from({ length: Math.min(Math.max(remainingRevivals, 0), 4) }, (_, i) => i);
</script>

<section
  class="coach-banner tone-{coachGuide.tone}"
  data-testid="turn-coach"
  aria-live="polite"
>
  <div class="coach-top">
    <span class="coach-badge">
      <span class="badge-dot"></span>
      {coachGuide.badge}
    </span>
    {#if inCheck && !isGameOver}
      <span class="check-alert">KING IN CHECK</span>
    {:else if activeCardName}
      <span class="card-mod-tag">[CARD MOD: {activeCardName.toUpperCase()}]</span>
    {/if}
  </div>

  {#if isMyTurn && !isGameOver}
    <div class="turn-stepper-bar" data-testid="turn-stepper-bar" aria-label="Turn progress">
      <div class="step-item" class:done={activeStepIndex > 1} class:current={activeStepIndex === 1}>
        <span class="step-num">{activeStepIndex > 1 ? '✓' : '1'}</span>
        <span class="step-text">Draw Card</span>
      </div>
      <span class="step-arrow" aria-hidden="true">›</span>
      <div class="step-item" class:done={activeStepIndex > 2} class:current={activeStepIndex === 2}>
        <span class="step-num">{activeStepIndex > 2 ? '✓' : '2'}</span>
        <span class="step-text">Play Action</span>
      </div>
      <span class="step-arrow" aria-hidden="true">›</span>
      <div class="step-item" class:current={activeStepIndex === 3}>
        <span class="step-num">3</span>
        <span class="step-text">End Turn</span>
      </div>
    </div>
  {/if}

  <h2 class="coach-headline">{coachGuide.headline}</h2>
  <p class="coach-instruction">{coachGuide.instruction}</p>

  {#if isMyTurn && !isGameOver && (remainingMoves > 0 || remainingRevivals > 0 || canSwap)}
    <div class="action-pips-row" data-testid="action-pips-row">
      {#if remainingRevivals > 0}
        <div class="pip-group revival-group">
          <span class="pip-label">REVIVALS:</span>
          <div class="pips">
            {#each revivalPips as _}
              <span class="pip pip-revival"></span>
            {/each}
          </div>
          <span class="pip-count">{remainingRevivals}</span>
        </div>
      {/if}
      {#if remainingMoves > 0}
        <div class="pip-group move-group">
          <span class="pip-label">MOVES:</span>
          <div class="pips">
            {#each movePips as _}
              <span class="pip pip-move"></span>
            {/each}
          </div>
          <span class="pip-count">{remainingMoves}</span>
        </div>
      {/if}
      {#if canSwap}
        <div class="pip-group swap-group">
          <span class="pip-label">SWAP:</span>
          <span class="pip pip-swap"></span>
          <span class="pip-count">1 PAIR</span>
        </div>
      {/if}
    </div>
  {/if}
</section>

<style>
  .coach-banner {
    padding: 12px 14px;
    border-radius: 8px;
    background-color: var(--bg-surface);
    border: 1px solid var(--border-strong);
    border-left: 4px solid var(--border-strong);
    display: flex;
    flex-direction: column;
    gap: 4px;
    transition: border-color 0.2s ease, background-color 0.2s ease;
  }

  .coach-banner.tone-your-turn {
    border-color: rgba(245, 158, 11, 0.45);
    border-left-color: var(--accent-gold);
    background-color: rgba(245, 158, 11, 0.07);
  }

  .coach-banner.tone-ability {
    border-color: rgba(16, 185, 129, 0.45);
    border-left-color: var(--accent-green);
    background-color: rgba(16, 185, 129, 0.08);
  }

  .coach-banner.tone-check {
    border-color: rgba(239, 68, 68, 0.55);
    border-left-color: var(--accent-red);
    background-color: rgba(239, 68, 68, 0.1);
  }

  .coach-banner.tone-opponent-turn {
    border-color: var(--border-color);
    border-left-color: var(--text-dim);
    background-color: var(--bg-surface);
  }

  .coach-top {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
  }

  .coach-badge {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    font-size: 0.64rem;
    font-weight: 700;
    letter-spacing: 0.05em;
    text-transform: uppercase;
    font-family: var(--font-mono);
    padding: 2px 7px;
    border-radius: 3px;
    background-color: rgba(255, 255, 255, 0.06);
    border: 1px solid var(--border-color);
    color: var(--text-muted);
  }

  .badge-dot {
    width: 6px;
    height: 6px;
    border-radius: 50%;
    background-color: currentColor;
  }

  .tone-your-turn .coach-badge {
    color: var(--accent-gold-bright);
    background-color: rgba(245, 158, 11, 0.16);
    border-color: rgba(245, 158, 11, 0.35);
  }

  .tone-ability .coach-badge {
    color: var(--accent-green);
    background-color: rgba(78, 222, 163, 0.15);
    border-color: rgba(78, 222, 163, 0.35);
  }

  .tone-check .coach-badge {
    color: #fca5a5;
    background-color: rgba(239, 68, 68, 0.2);
    border-color: rgba(239, 68, 68, 0.45);
  }

  .card-mod-tag {
    font-family: var(--font-mono);
    font-size: 0.62rem;
    color: var(--text-muted);
    letter-spacing: 0.04em;
  }

  .check-alert {
    font-size: 0.64rem;
    font-weight: 800;
    letter-spacing: 0.06em;
    padding: 2px 6px;
    border-radius: 3px;
    background-color: var(--accent-red);
    color: #ffffff;
    font-family: var(--font-mono);
  }

  .coach-headline {
    font-size: 0.98rem;
    font-weight: 700;
    color: var(--text-main);
    line-height: 1.25;
  }

  .coach-instruction {
    font-size: 0.8rem;
    color: var(--text-muted);
    line-height: 1.35;
  }

  .turn-stepper-bar {
    display: flex;
    align-items: center;
    gap: 6px;
    padding: 4px 8px;
    margin: 2px 0;
    border-radius: 5px;
    background-color: rgba(11, 14, 21, 0.45);
    border: 1px solid rgba(255, 255, 255, 0.07);
  }

  .step-item {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    font-family: var(--font-mono);
    font-size: 0.64rem;
    color: var(--text-dim);
    font-weight: 600;
  }

  .step-item.current {
    color: var(--accent-gold-bright);
    font-weight: 800;
  }

  .step-item.done {
    color: var(--accent-green);
  }

  .step-num {
    width: 15px;
    height: 15px;
    border-radius: 50%;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    font-size: 0.58rem;
    background-color: rgba(255, 255, 255, 0.08);
    border: 1px solid rgba(255, 255, 255, 0.14);
  }

  .step-item.current .step-num {
    background-color: var(--accent-gold);
    border-color: var(--accent-gold-bright);
    color: #10131a;
    box-shadow: 0 0 8px rgba(245, 158, 11, 0.5);
  }

  .step-item.done .step-num {
    background-color: rgba(78, 222, 163, 0.2);
    border-color: var(--accent-green);
    color: var(--accent-green);
  }

  .step-arrow {
    color: var(--text-dim);
    font-size: 0.75rem;
    opacity: 0.6;
  }

  .action-pips-row {
    display: flex;
    align-items: center;
    gap: 10px;
    flex-wrap: wrap;
    margin-top: 4px;
    padding-top: 6px;
    border-top: 1px solid rgba(255, 255, 255, 0.08);
  }

  .pip-group {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    font-family: var(--font-mono);
    font-size: 0.64rem;
    font-weight: 700;
  }

  .pip-label {
    color: var(--text-muted);
  }

  .pips {
    display: inline-flex;
    align-items: center;
    gap: 4px;
  }

  .pip {
    width: 9px;
    height: 9px;
    border-radius: 50%;
    display: inline-block;
  }

  .pip-move {
    background-color: #60a5fa;
    box-shadow: 0 0 6px rgba(96, 165, 250, 0.75);
  }

  .pip-revival {
    background-color: var(--accent-green);
    box-shadow: 0 0 6px var(--accent-green-glow);
  }

  .pip-swap {
    background-color: var(--accent-gold);
    box-shadow: 0 0 6px var(--accent-gold-glow);
  }

  .move-group .pip-count {
    color: #93c5fd;
  }

  .revival-group .pip-count {
    color: var(--accent-green);
  }

  .swap-group .pip-count {
    color: var(--accent-gold-bright);
  }
</style>
