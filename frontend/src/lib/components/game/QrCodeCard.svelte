<script lang="ts">
  import { defaultQrCodeService, type IQrCodeGenerator } from '../../services/qr/qrCodeService';

  export let url: string;
  export let title: string = 'Scan to Join Match';
  export let caption: string = 'Point your phone camera at the QR code to join instantly as Black.';
  export let qrGenerator: IQrCodeGenerator = defaultQrCodeService;

  let svgContent: string = '';
  let errorMessage: string = '';
  let isGenerating: boolean = false;

  async function renderQr(targetUrl: string) {
    if (!targetUrl || !targetUrl.trim()) {
      svgContent = '';
      errorMessage = 'No invitation link available.';
      return;
    }

    isGenerating = true;
    errorMessage = '';
    try {
      svgContent = await qrGenerator.generateSvg(targetUrl, {
        width: 176,
        margin: 1
      });
    } catch (err: any) {
      svgContent = '';
      errorMessage = err?.message || 'Unable to generate QR code.';
    } finally {
      isGenerating = false;
    }
  }

  $: renderQr(url);
</script>

<div class="qr-code-card" data-testid="qr-code-card">
  <div class="qr-header">
    <span class="qr-badge">Camera Scan</span>
    <span class="qr-title">{title}</span>
  </div>

  <div class="qr-frame" data-testid="qr-code-frame" aria-label="Invitation QR Code">
    {#if isGenerating}
      <div class="qr-placeholder" data-testid="qr-loading">Generating QR...</div>
    {:else if errorMessage}
      <div class="qr-error" data-testid="qr-error">{errorMessage}</div>
    {:else if svgContent}
      <div class="qr-svg-wrapper" data-testid="qr-svg-wrapper">
        {@html svgContent}
      </div>
    {/if}
  </div>

  <p class="qr-caption">{caption}</p>
</div>

<style>
  .qr-code-card {
    display: flex;
    flex-direction: column;
    align-items: center;
    background-color: var(--bg-primary);
    border: 1px solid var(--border-color);
    border-radius: 8px;
    padding: 16px;
    margin-bottom: 20px;
  }

  .qr-header {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-bottom: 12px;
  }

  .qr-badge {
    font-size: 0.65rem;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.06em;
    color: var(--accent-gold);
    background-color: rgba(245, 158, 11, 0.12);
    border: 1px solid rgba(245, 158, 11, 0.3);
    padding: 2px 7px;
    border-radius: 4px;
    font-family: var(--font-mono);
  }

  .qr-title {
    font-size: 0.88rem;
    font-weight: 700;
    color: var(--text-main);
  }

  .qr-frame {
    background-color: #ffffff;
    padding: 10px;
    border-radius: 8px;
    box-shadow: 0 4px 14px rgba(0, 0, 0, 0.35);
    display: flex;
    align-items: center;
    justify-content: center;
    min-width: 176px;
    min-height: 176px;
    margin-bottom: 10px;
  }

  .qr-svg-wrapper {
    width: 168px;
    height: 168px;
    display: flex;
    align-items: center;
    justify-content: center;
  }

  .qr-svg-wrapper :global(svg) {
    width: 100%;
    height: 100%;
    display: block;
  }

  .qr-placeholder {
    font-size: 0.78rem;
    color: #475569;
    font-weight: 600;
  }

  .qr-error {
    font-size: 0.78rem;
    color: #dc2626;
    padding: 8px;
    text-align: center;
  }

  .qr-caption {
    font-size: 0.78rem;
    color: var(--text-muted);
    max-width: 320px;
    line-height: 1.35;
    margin: 0;
  }
</style>
