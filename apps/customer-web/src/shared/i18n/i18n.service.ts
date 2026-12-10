import { DOCUMENT } from '@angular/common';
import { Injectable, computed, effect, inject, signal } from '@angular/core';
import {
  DEFAULT_LANGUAGE,
  LANGUAGES,
  LanguageCode,
  LanguageMeta,
  TranslationDictionary,
  Translations,
} from './languages';

const STORAGE_KEY = 'tc.language';

@Injectable({ providedIn: 'root' })
export class I18nService {
  private readonly document = inject(DOCUMENT);
  private readonly dictionaries = new Map<LanguageCode, TranslationDictionary>();
  private readonly _language = signal<LanguageCode>(readInitialLanguage());

  readonly languages = LANGUAGES;
  readonly language = this._language.asReadonly();

  readonly meta = computed<LanguageMeta>(
    () => LANGUAGES.find((language) => language.code === this._language()) ?? LANGUAGES[0],
  );
  readonly dir = computed(() => this.meta().dir);
  readonly locale = computed(() => this.meta().locale);

  constructor() {
    effect(() => {
      const meta = this.meta();
      const html = this.document.documentElement;
      html.setAttribute('lang', meta.code);
      html.setAttribute('dir', meta.dir);

      try {
        localStorage.setItem(STORAGE_KEY, meta.code);
      } catch {
        // Storage can be unavailable; language still applies.
      }
    });
  }

  register(translations: Translations): void {
    (Object.keys(translations) as LanguageCode[]).forEach((code) =>
      this.registerLanguage(code, translations[code]),
    );
  }

  registerLanguage(code: LanguageCode, dictionary: TranslationDictionary): void {
    const existing = this.dictionaries.get(code) ?? {};
    this.dictionaries.set(code, { ...existing, ...dictionary });
  }

  use(code: LanguageCode): void {
    this._language.set(code);
  }

  /**
   * Resolves a translated string, falling back to English, then to the key's
   * fallback (or the key itself). Supports {token} interpolation.
   */
  t(key: string, params?: Record<string, string | number>, fallback?: string): string {
    const language = this._language();
    const template =
      this.dictionaries.get(language)?.[key] ??
      this.dictionaries.get(DEFAULT_LANGUAGE)?.[key] ??
      fallback ??
      key;

    if (!params) {
      return template;
    }

    return Object.entries(params).reduce(
      (result, [name, value]) => result.replaceAll(`{${name}}`, String(value)),
      template,
    );
  }
}

function readInitialLanguage(): LanguageCode {
  try {
    const stored = localStorage.getItem(STORAGE_KEY);
    if (stored === 'en' || stored === 'ar') {
      return stored;
    }
  } catch {
    // Ignore storage access errors.
  }

  const preferred = typeof navigator !== 'undefined' ? navigator.language.toLowerCase() : 'en';
  return preferred.startsWith('ar') ? 'ar' : DEFAULT_LANGUAGE;
}
