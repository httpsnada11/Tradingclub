import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { Inject, Injectable } from '@angular/core';
import { AppConfig, APP_CONFIG_TOKEN } from '../../../shared/config/app-config';
import { buildSafeExternalUrl } from '../../../shared/utils/safe-external-url';

export type CalculatorEmbedTheme = 'light' | 'dark';

export interface CalculatorEmbedTarget {
  url: string;
  trustedUrl: SafeResourceUrl;
}

const SUPPORTED_LOCALES = ['en'] as const;
const DARK_THEME_FLAG = 'Calculator:SupportsDarkTheme';

@Injectable({ providedIn: 'root' })
export class TradingCalculatorEmbedService {
  readonly darkThemeSupported: boolean;

  constructor(
    private readonly sanitizer: DomSanitizer,
    @Inject(APP_CONFIG_TOKEN) private readonly config: AppConfig,
  ) {
    this.darkThemeSupported = this.config.featureFlags[DARK_THEME_FLAG] === true;
  }

  build(theme: string, language: string): CalculatorEmbedTarget | null {
    const url = this.buildUrl(theme, language);
    if (!url) return null;

    return {
      url,
      trustedUrl: this.sanitizer.bypassSecurityTrustResourceUrl(url),
    };
  }

  buildUrl(theme: string, language: string): string | null {
    const resolvedTheme =
      this.darkThemeSupported && this.normalizeTheme(theme) === 'dark' ? 'dark' : 'light';
    const resolvedLocale = this.normalizeLocale(language);

    return buildSafeExternalUrl({
      baseUrl: this.config.calculator.embedUrl,
      allowedHosts: this.config.calculator.allowedHosts,
      params: {
        theme: resolvedTheme,
        locale: resolvedLocale,
      },
    });
  }

  private normalizeTheme(theme: string): CalculatorEmbedTheme {
    return theme === 'tokyo-night' ? 'dark' : 'light';
  }

  private normalizeLocale(language: string): string {
    return SUPPORTED_LOCALES.find((locale) => locale === language) ?? 'en';
  }
}
