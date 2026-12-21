import { DomSanitizer } from '@angular/platform-browser';
import { APP_CONFIG, AppConfig } from '../../../shared/config/app-config';
import { TradingCalculatorEmbedService } from './trading-calculator-embed.service';

function configWith(overrides: {
  embedUrl?: string;
  allowedHosts?: readonly string[];
  supportsDarkTheme?: boolean;
}): AppConfig {
  return {
    ...APP_CONFIG,
    footerLinks: [...APP_CONFIG.footerLinks],
    calculator: {
      embedUrl: overrides.embedUrl ?? APP_CONFIG.calculator.embedUrl,
      allowedHosts: overrides.allowedHosts ?? [...APP_CONFIG.calculator.allowedHosts],
    },
    featureFlags: {
      ...APP_CONFIG.featureFlags,
      'Calculator:SupportsDarkTheme':
        overrides.supportsDarkTheme ?? APP_CONFIG.featureFlags['Calculator:SupportsDarkTheme'] ?? false,
    },
  };
}

function serviceWith(overrides: {
  embedUrl?: string;
  allowedHosts?: readonly string[];
  supportsDarkTheme?: boolean;
} = {}): TradingCalculatorEmbedService {
  const sanitizer = {
    bypassSecurityTrustResourceUrl: (url: string) => url,
  } as unknown as DomSanitizer;
  return new TradingCalculatorEmbedService(sanitizer, configWith(overrides));
}

describe('TradingCalculatorEmbedService', () => {
  it('builds a validated URL with exactly theme and locale parameters', () => {
    const service = serviceWith();

    const target = service.build('tokyo-night-light', 'en');

    expect(target).not.toBeNull();
    expect(target?.url).toBe('https://calc.tradequo.com/?theme=light&locale=en');
    expect(target?.trustedUrl).toBeTruthy();

    const url = new URL(target!.url);
    expect(Array.from(url.searchParams.keys())).toEqual(['theme', 'locale']);
    expect(url.searchParams.get('theme')).toBe('light');
    expect(url.searchParams.get('locale')).toBe('en');
  });

  it('falls back to light when the theme is outside the whitelist', () => {
    const service = serviceWith({ supportsDarkTheme: true });

    expect(service.buildUrl('solarized-dark', 'en')).toBe(
      'https://calc.tradequo.com/?theme=light&locale=en',
    );
  });

  it('only sends dark when the feature flag is enabled', () => {
    expect(serviceWith({ supportsDarkTheme: false }).buildUrl('tokyo-night', 'en')).toContain(
      'theme=light',
    );
    expect(serviceWith({ supportsDarkTheme: true }).buildUrl('tokyo-night', 'en')).toContain(
      'theme=dark',
    );
    expect(serviceWith({ supportsDarkTheme: true }).buildUrl('tokyo-night-light', 'en')).toContain(
      'theme=light',
    );
  });

  it('falls back to en for an unsupported locale', () => {
    expect(serviceWith().buildUrl('tokyo-night-light', 'fr')).toContain('locale=en');
  });

  it('rejects an http base URL', () => {
    expect(serviceWith({ embedUrl: 'http://calc.tradequo.com' }).buildUrl('tokyo-night-light', 'en')).toBeNull();
  });

  it('rejects a base URL on another host', () => {
    expect(serviceWith({ embedUrl: 'https://evil.example' }).buildUrl('tokyo-night-light', 'en')).toBeNull();
  });

  it('rejects userinfo even when the hostname is allowlisted', () => {
    expect(serviceWith({ embedUrl: 'https://user@calc.tradequo.com' }).buildUrl('tokyo-night-light', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: 'https://calc.tradequo.com@evil.example' }).buildUrl('tokyo-night-light', 'en')).toBeNull();
  });

  it('rejects javascript, data and empty base URLs', () => {
    expect(serviceWith({ embedUrl: 'javascript:alert(1)' }).buildUrl('tokyo-night-light', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: 'data:text/html,hi' }).buildUrl('tokyo-night-light', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: '' }).buildUrl('tokyo-night-light', 'en')).toBeNull();
  });
});
