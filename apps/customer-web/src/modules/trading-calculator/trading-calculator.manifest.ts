import { ModuleManifest } from '../../shared/contracts/module';

export const TRADING_CALCULATOR_MANIFEST: ModuleManifest = {
  id: 'trading-calculator',
  route: '/trading-calculator',
  nameKey: 'module.trading-calculator.name',
  descriptionKey: 'module.trading-calculator.description',
  icon: 'calculator',
  layout: 'app-shell',
  order: 20,
  fullBleed: true,
  hideFooter: true,
  enabled: true,
};
