import { ModuleManifest } from '../../shared/contracts/module';

export const TRADINGVIEW_MANIFEST: ModuleManifest = {
  id: 'tradingview',
  route: '/tradingview',
  nameKey: 'module.tradingview.name',
  descriptionKey: 'module.tradingview.description',
  icon: 'chart',
  layout: 'app-shell-immersive',
  order: 16,
  enabled: true,
};
