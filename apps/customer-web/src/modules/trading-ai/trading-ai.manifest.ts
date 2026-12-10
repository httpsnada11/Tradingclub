import { ModuleManifest } from '../../shared/contracts/module';

export const TRADING_AI_MANIFEST: ModuleManifest = {
  id: 'trading-ai',
  route: '/trading-ai',
  nameKey: 'module.trading-ai.name',
  descriptionKey: 'module.trading-ai.description',
  icon: 'sparkles',
  layout: 'app-shell-immersive',
  order: 4,
  enabled: true,
};
