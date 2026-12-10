import { ModuleRegistration } from '../../shared/contracts/module';
import { SOCIAL_TRADING_MANIFEST } from './social-trading.manifest';

export { SOCIAL_TRADING_MANIFEST } from './social-trading.manifest';

export const socialTradingRegistration: ModuleRegistration = {
  manifest: SOCIAL_TRADING_MANIFEST,
  loadComponent: () =>
    import('./pages/social-trading-page.component').then(
      (module) => module.SocialTradingPageComponent,
    ),
};
