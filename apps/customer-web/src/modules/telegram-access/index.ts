import { ModuleRegistration } from '../../shared/contracts/module';
import { TELEGRAM_ACCESS_MANIFEST } from './telegram-access.manifest';

export { TELEGRAM_ACCESS_MANIFEST } from './telegram-access.manifest';

export const telegramAccessRegistration: ModuleRegistration = {
  manifest: TELEGRAM_ACCESS_MANIFEST,
  loadComponent: () =>
    import('./pages/telegram-access-page.component').then(
      (module) => module.TelegramAccessPageComponent,
    ),
};
