import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
  provideZoneChangeDetection,
} from '@angular/core';
import { provideRouter, TitleStrategy, withInMemoryScrolling } from '@angular/router';
import { moduleTranslations } from '../modules/registry/module-translations';
import { authInterceptor } from '../shared/auth/auth.interceptor';
import { I18nTitleStrategy } from '../shared/i18n/i18n-title.strategy';
import { I18nService } from '../shared/i18n/i18n.service';
import { shellTranslations } from '../shell/i18n/shell.translations';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes, withInMemoryScrolling({ scrollPositionRestoration: 'top' })),
    { provide: TitleStrategy, useClass: I18nTitleStrategy },
    provideHttpClient(withInterceptors([authInterceptor])),
    provideAppInitializer(() => {
      const i18n = inject(I18nService);
      [shellTranslations, ...moduleTranslations].forEach((translations) =>
        i18n.register(translations),
      );
    }),
  ],
};
