import { ModuleRegistration } from '../../shared/contracts/module';
import { MARKET_ANALYSIS_MANIFEST } from './market-analysis.manifest';

export { MARKET_ANALYSIS_MANIFEST } from './market-analysis.manifest';

export const marketAnalysisRegistration: ModuleRegistration = {
  manifest: MARKET_ANALYSIS_MANIFEST,
  loadComponent: () =>
    import('./pages/market-analysis-page.component').then(
      (module) => module.MarketAnalysisPageComponent,
    ),
};
