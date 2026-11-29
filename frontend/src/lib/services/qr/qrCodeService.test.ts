import { describe, it, expect } from 'vitest';
import { QrCodeService } from './qrCodeService';

describe('QrCodeService', () => {
  const service = new QrCodeService();

  it('generates valid SVG markup for an invitation URL', async () => {
    const svg = await service.generateSvg('http://localhost:5173/join/token-abc-123');
    expect(svg).toContain('<svg');
    expect(svg).toContain('</svg>');
  });

  it('generates a valid SVG data URL for an invitation URL', async () => {
    const dataUrl = await service.generateDataUrl('http://localhost:5173/join/token-abc-123');
    expect(dataUrl).toMatch(/^data:image\/svg\+xml;utf8,/);
    expect(decodeURIComponent(dataUrl)).toContain('<svg');
  });

  it('throws an error when payload is empty or whitespace', async () => {
    await expect(service.generateSvg('')).rejects.toThrow('Cannot generate QR code for an empty payload.');
    await expect(service.generateDataUrl('   ')).rejects.toThrow('Cannot generate QR code for an empty payload.');
  });
});
