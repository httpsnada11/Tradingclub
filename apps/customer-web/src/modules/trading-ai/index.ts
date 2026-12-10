import { ModuleRegistration } from '../../shared/contracts/module';
import { TRADING_AI_MANIFEST } from './trading-ai.manifest';

export { TRADING_AI_MANIFEST } from './trading-ai.manifest';

export const tradingAiRegistration: ModuleRegistration = {
  manifest: TRADING_AI_MANIFEST,
  loadComponent: () =>
    import('./pages/trading-ai-page.component').then((module) => module.TradingAiPageComponent),
};
