import { ModuleRegistration } from '../../shared/contracts/module';
import { STRATEGIES_SCANNERS_MANIFEST } from './strategies-scanners.manifest';

export { STRATEGIES_SCANNERS_MANIFEST } from './strategies-scanners.manifest';

export const strategiesScannersRegistration: ModuleRegistration = {
  manifest: STRATEGIES_SCANNERS_MANIFEST,
  loadComponent: () =>
    import('./pages/strategies-scanners-page.component').then(
      (module) => module.StrategiesScannersPageComponent,
    ),
};
