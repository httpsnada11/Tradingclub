export type LanguageCode = 'en' | 'ar';
export type TextDirection = 'ltr' | 'rtl';

export interface LanguageMeta {
  code: LanguageCode;
  label: string;
  dir: TextDirection;
  locale: string;
}

export const LANGUAGES: readonly LanguageMeta[] = [
  { code: 'en', label: 'English', dir: 'ltr', locale: 'en-US' },
  { code: 'ar', label: 'العربية', dir: 'rtl', locale: 'ar-EG' },
];

export const DEFAULT_LANGUAGE: LanguageCode = 'en';

export type TranslationDictionary = Record<string, string>;
export type Translations = Record<LanguageCode, TranslationDictionary>;
