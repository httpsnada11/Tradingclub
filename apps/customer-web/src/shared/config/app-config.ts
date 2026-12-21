import { InjectionToken } from '@angular/core';
import type { LanguageCode } from '../i18n/languages';

export interface FooterLink {
  labelKey: string;
  href: string;
}

export interface AppConfig {
  appName: string;
  taglineKey: string;
  apiBaseUrl: string;
  defaultLanguage: LanguageCode;
  disclaimerUrl: string;
  footerLinks: FooterLink[];
  calculator: {
    embedUrl: string;
    allowedHosts: readonly string[];
  };
  featureFlags: Readonly<Record<string, boolean>>;
}

export const APP_CONFIG: AppConfig = {
  appName: 'Tradingclub',
  taglineKey: 'shell.footer.tagline',
  apiBaseUrl: '/api',
  defaultLanguage: 'en',
  disclaimerUrl: '#',
  footerLinks: [
    { labelKey: 'shell.footer.terms', href: '#' },
    { labelKey: 'shell.footer.contact', href: '#' },
  ],
  calculator: {
    embedUrl: 'https://calc.tradequo.com',
    allowedHosts: ['calc.tradequo.com'],
  },
  featureFlags: {
    'Calculator:SupportsDarkTheme': false,
  },
};

export const APP_CONFIG_TOKEN = new InjectionToken<AppConfig>('APP_CONFIG', {
  providedIn: 'root',
  factory: () => APP_CONFIG,
});
