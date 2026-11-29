import QRCode from 'qrcode';

export interface QrCodeOptions {
  width?: number;
  margin?: number;
  darkColor?: string;
  lightColor?: string;
  errorCorrectionLevel?: 'L' | 'M' | 'Q' | 'H';
}

/**
 * Dependency Inversion Principle (DIP) & Interface Segregation Principle (ISP):
 * Abstraction for generating QR representations from an invitation payload/URL.
 */
export interface IQrCodeGenerator {
  generateSvg(payload: string, options?: QrCodeOptions): Promise<string>;
  generateDataUrl(payload: string, options?: QrCodeOptions): Promise<string>;
}

/**
 * Single Responsibility Principle (SRP):
 * Responsible solely for transforming a string payload into a styled QR Code SVG or Data URL.
 */
export class QrCodeService implements IQrCodeGenerator {
  private readonly defaultOptions: Required<QrCodeOptions> = {
    width: 184,
    margin: 1,
    darkColor: '#0f172a',
    lightColor: '#ffffff',
    errorCorrectionLevel: 'M'
  };

  async generateSvg(payload: string, options?: QrCodeOptions): Promise<string> {
    const trimmed = payload?.trim();
    if (!trimmed) {
      throw new Error('Cannot generate QR code for an empty payload.');
    }

    const merged = { ...this.defaultOptions, ...options };
    return QRCode.toString(trimmed, {
      type: 'svg',
      width: merged.width,
      margin: merged.margin,
      errorCorrectionLevel: merged.errorCorrectionLevel,
      color: {
        dark: merged.darkColor,
        light: merged.lightColor
      }
    });
  }

  async generateDataUrl(payload: string, options?: QrCodeOptions): Promise<string> {
    const svg = await this.generateSvg(payload, options);
    const encoded = encodeURIComponent(svg)
      .replace(/'/g, '%27')
      .replace(/"/g, '%22');
    return `data:image/svg+xml;utf8,${encoded}`;
  }
}

export const defaultQrCodeService: IQrCodeGenerator = new QrCodeService();
