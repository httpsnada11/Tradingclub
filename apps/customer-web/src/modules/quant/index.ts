import { ModuleRegistration } from '../../shared/contracts/module';
import { QUANT_MANIFEST } from './quant.manifest';

export { QUANT_MANIFEST } from './quant.manifest';

export const quantRegistration: ModuleRegistration = {
  manifest: QUANT_MANIFEST,
  loadComponent: () =>
    import('./pages/quant-page.component').then((module) => module.QuantPageComponent),
};
