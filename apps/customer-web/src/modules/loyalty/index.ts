import { ModuleRegistration } from '../../shared/contracts/module';
import { LOYALTY_MANIFEST } from './loyalty.manifest';

export { LOYALTY_MANIFEST } from './loyalty.manifest';

export const loyaltyRegistration: ModuleRegistration = {
  manifest: LOYALTY_MANIFEST,
  loadComponent: () =>
    import('./pages/loyalty-page.component').then((module) => module.LoyaltyPageComponent),
};
