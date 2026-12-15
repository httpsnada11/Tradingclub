import { Injectable, computed, inject, signal } from '@angular/core';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { ContentLanguage, Impact } from '../types/calendar.types';
import { CalendarContentKey, calendarContent } from './calendar.translations';

@Injectable()
export class CalendarContentService {
  private readonly i18n = inject(I18nService);
  private readonly _language = signal<ContentLanguage>(this.initialLanguage());

  readonly language = this._language.asReadonly();
  readonly locale = computed(() => (this._language() === 'es' ? 'es-ES' : 'en-US'));

  setLanguage(language: ContentLanguage): void {
    this._language.set(language);
  }

  t(key: CalendarContentKey, params?: Record<string, string | number>): string {
    const dictionary = calendarContent[this._language()] ?? calendarContent.en;
    const template = dictionary[key] ?? calendarContent.en[key] ?? key;
    if (!params) {
      return template;
    }
    return Object.entries(params).reduce(
      (result, [name, value]) => result.replaceAll(`{${name}}`, String(value)),
      template,
    );
  }

  impactLabel(impact: Impact): string {
    return this.t(`calendar.impact.${impact}` as CalendarContentKey);
  }

  private initialLanguage(): ContentLanguage {
    const appLanguage: string = this.i18n.language();
    return appLanguage === 'es' ? 'es' : 'en';
  }
}
