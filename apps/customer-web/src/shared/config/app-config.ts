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
};
