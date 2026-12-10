import { ModuleRegistration } from '../../shared/contracts/module';
import { TRADING_CALCULATOR_MANIFEST } from './trading-calculator.manifest';

export { TRADING_CALCULATOR_MANIFEST } from './trading-calculator.manifest';

export const tradingCalculatorRegistration: ModuleRegistration = {
  manifest: TRADING_CALCULATOR_MANIFEST,
  loadComponent: () =>
    import('./pages/trading-calculator-page.component').then(
      (module) => module.TradingCalculatorPageComponent,
    ),
};
