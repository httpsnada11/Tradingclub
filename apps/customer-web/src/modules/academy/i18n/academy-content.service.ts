import { Injectable, computed, inject, signal } from '@angular/core';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { ContentLanguage } from '../types/academy.types';
import { AcademyContentKey, academyContent } from './academy.translations';

@Injectable()
export class AcademyContentService {
  private readonly i18n = inject(I18nService);
  private readonly _language = signal<ContentLanguage>(this.initialLanguage());

  readonly language = this._language.asReadonly();
  readonly locale = computed(() => (this._language() === 'es' ? 'es-ES' : 'en-US'));

  setLanguage(language: ContentLanguage): void {
    this._language.set(language);
  }

  t(key: AcademyContentKey, params?: Record<string, string | number>): string {
    const dictionary = academyContent[this._language()] ?? academyContent.en;
    const template = dictionary[key] ?? academyContent.en[key] ?? key;
    if (!params) {
      return template;
    }
    return Object.entries(params).reduce(
      (result, [name, value]) => result.replaceAll(`{${name}}`, String(value)),
      template,
    );
  }

  private initialLanguage(): ContentLanguage {
    return String(this.i18n.language()) === 'es' ? 'es' : 'en';
  }
}
