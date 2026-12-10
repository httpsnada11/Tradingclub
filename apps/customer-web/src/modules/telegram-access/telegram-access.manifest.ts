import { ModuleManifest } from '../../shared/contracts/module';

export const TELEGRAM_ACCESS_MANIFEST: ModuleManifest = {
  id: 'telegram-access',
  route: '/telegram-access',
  nameKey: 'module.telegram-access.name',
  descriptionKey: 'module.telegram-access.description',
  icon: 'send',
  layout: 'app-shell',
  order: 8,
  entitlement: 'telegram-access',
  enabled: true,
};
