import { ModuleManifest } from '../../shared/contracts/module';

export const MARKET_ANALYSIS_MANIFEST: ModuleManifest = {
  id: 'market-analysis',
  route: '/market-analysis',
  nameKey: 'module.market-analysis.name',
  descriptionKey: 'module.market-analysis.description',
  icon: 'trending-up',
  layout: 'app-shell',
  order: 17,
  enabled: true,
};
