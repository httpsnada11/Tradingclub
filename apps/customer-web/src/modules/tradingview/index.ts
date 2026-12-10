import { ModuleRegistration } from '../../shared/contracts/module';
import { TRADINGVIEW_MANIFEST } from './tradingview.manifest';

export { TRADINGVIEW_MANIFEST } from './tradingview.manifest';

export const tradingViewRegistration: ModuleRegistration = {
  manifest: TRADINGVIEW_MANIFEST,
  loadComponent: () =>
    import('./pages/tradingview-page.component').then((module) => module.TradingViewPageComponent),
};
