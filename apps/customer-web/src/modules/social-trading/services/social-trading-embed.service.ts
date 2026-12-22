import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { Inject, Injectable } from '@angular/core';
import { AppConfig, APP_CONFIG_TOKEN } from '../../../shared/config/app-config';
import { buildSafeExternalUrl } from '../../../shared/utils/safe-external-url';

export interface SocialTradingEmbedTarget {
  url: string;
  trustedUrl: SafeResourceUrl;
}

const SUPPORTED_LANGS = ['en'] as const;
const LIGHT_THEME_FLAG = 'SocialTrading:SupportsLightTheme';

@Injectable({ providedIn: 'root' })
export class SocialTradingEmbedService {
  readonly lightThemeSupported: boolean;

  constructor(
    private readonly sanitizer: DomSanitizer,
    @Inject(APP_CONFIG_TOKEN) private readonly config: AppConfig,
  ) {
    this.lightThemeSupported = this.config.featureFlags[LIGHT_THEME_FLAG] === true;
  }

  build(theme: string, language: string): SocialTradingEmbedTarget | null {
    const url = this.buildUrl(theme, language);
    if (!url) return null;
    return { url, trustedUrl: this.sanitizer.bypassSecurityTrustResourceUrl(url) };
  }

  buildUrl(theme: string, language: string): string | null {
    const resolvedTheme =
      this.lightThemeSupported && this.normalizeTheme(theme) === 'light' ? 'light' : 'dark';
    const resolvedLang = this.normalizeLang(language);

    return buildSafeExternalUrl({
      baseUrl: this.config.socialTrading.embedUrl,
      allowedHosts: this.config.socialTrading.allowedHosts,
      params: {
        lang: resolvedLang,
        theme: resolvedTheme,
        layout: 'embedded',
      },
    });
  }

  isConfigured(): boolean {
    return (this.config.socialTrading.embedUrl || '').trim().length > 0;
  }

  private normalizeTheme(theme: string): 'light' | 'dark' {
    return theme === 'tokyo-night-light' ? 'light' : 'dark';
  }

  private normalizeLang(language: string): string {
    return SUPPORTED_LANGS.find((lang) => lang === language) ?? 'en';
  }
}
