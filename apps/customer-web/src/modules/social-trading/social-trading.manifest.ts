import { ModuleManifest } from '../../shared/contracts/module';

export const SOCIAL_TRADING_MANIFEST: ModuleManifest = {
  id: 'social-trading',
  route: '/social-trading',
  nameKey: 'module.social-trading.name',
  descriptionKey: 'module.social-trading.description',
  icon: 'share',
  layout: 'app-shell-immersive',
  order: 14,
  fullBleed: true,
  hideFooter: true,
  enabled: true,
};
