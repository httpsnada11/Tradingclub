import { DomSanitizer } from '@angular/platform-browser';
import { APP_CONFIG, AppConfig } from '../../../shared/config/app-config';
import { SocialTradingEmbedService } from './social-trading-embed.service';

function configWith(overrides: {
  embedUrl?: string;
  allowedHosts?: readonly string[];
  supportsLightTheme?: boolean;
}): AppConfig {
  return {
    ...APP_CONFIG,
    footerLinks: [...APP_CONFIG.footerLinks],
    socialTrading: {
      embedUrl: overrides.embedUrl ?? APP_CONFIG.socialTrading.embedUrl,
      allowedHosts: overrides.allowedHosts ?? [...APP_CONFIG.socialTrading.allowedHosts],
    },
    featureFlags: {
      ...APP_CONFIG.featureFlags,
      'SocialTrading:SupportsLightTheme': overrides.supportsLightTheme ?? true,
    },
  };
}

function serviceWith(overrides: Parameters<typeof configWith>[0] = {}): SocialTradingEmbedService {
  const sanitizer = { bypassSecurityTrustResourceUrl: (url: string) => url } as unknown as DomSanitizer;
  return new SocialTradingEmbedService(sanitizer, configWith(overrides));
}

describe('SocialTradingEmbedService', () => {
  it('builds a validated URL with exactly lang, theme and layout', () => {
    const target = serviceWith().build('tokyo-night', 'en');
    expect(target).not.toBeNull();
    const url = new URL(target!.url);
    expect(url.origin + url.pathname).toBe('https://copy.mymaamarkets.com/external/copy-trading/leaderboard');
    expect(Array.from(url.searchParams.keys())).toEqual(['lang', 'theme', 'layout']);
    expect(url.searchParams.get('lang')).toBe('en');
    expect(url.searchParams.get('theme')).toBe('dark');
    expect(url.searchParams.get('layout')).toBe('embedded');
  });

  it('is configured without a widget key and renders the embed URL', () => {
    const service = serviceWith();
    expect(service.isConfigured()).toBeTrue();
    expect(service.buildUrl('tokyo-night', 'en')).not.toBeNull();
  });

  it('is not configured when the embed URL is empty', () => {
    const service = serviceWith({ embedUrl: '' });
    expect(service.isConfigured()).toBeFalse();
    expect(service.buildUrl('tokyo-night', 'en')).toBeNull();
    expect(service.build('tokyo-night', 'en')).toBeNull();
  });

  it('falls back to dark when theme is outside whitelist', () => {
    expect(serviceWith().buildUrl('solarized', 'en')).toContain('theme=dark');
  });

  it('sends the current theme when light is supported and forces dark otherwise', () => {
    expect(serviceWith({ supportsLightTheme: true }).buildUrl('tokyo-night-light', 'en')).toContain('theme=light');
    expect(serviceWith({ supportsLightTheme: true }).buildUrl('tokyo-night', 'en')).toContain('theme=dark');
    expect(serviceWith({ supportsLightTheme: false }).buildUrl('tokyo-night-light', 'en')).toContain('theme=dark');
  });

  it('falls back to en for unsupported lang', () => {
    expect(serviceWith().buildUrl('tokyo-night', 'fr')).toContain('lang=en');
  });

  it('rejects tampered base URLs (other host, http, userinfo, javascript, data, empty)', () => {
    expect(serviceWith({ embedUrl: 'https://evil.example/external/copy-trading/leaderboard' }).buildUrl('tokyo-night', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: 'http://copy.mymaamarkets.com/external/copy-trading/leaderboard' }).buildUrl('tokyo-night', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: 'https://user@copy.mymaamarkets.com/external/copy-trading/leaderboard' }).buildUrl('tokyo-night', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: 'https://copy.mymaamarkets.com@evil.example' }).buildUrl('tokyo-night', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: 'javascript:alert(1)' }).buildUrl('tokyo-night', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: 'data:text/html,hi' }).buildUrl('tokyo-night', 'en')).toBeNull();
    expect(serviceWith({ embedUrl: '' }).buildUrl('tokyo-night', 'en')).toBeNull();
  });
});
