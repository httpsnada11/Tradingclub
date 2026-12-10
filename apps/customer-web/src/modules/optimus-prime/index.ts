import { ModuleRegistration } from '../../shared/contracts/module';
import { OPTIMUS_PRIME_MANIFEST } from './optimus-prime.manifest';

export { OPTIMUS_PRIME_MANIFEST } from './optimus-prime.manifest';

export const optimusPrimeRegistration: ModuleRegistration = {
  manifest: OPTIMUS_PRIME_MANIFEST,
  loadComponent: () =>
    import('./pages/optimus-prime-page.component').then(
      (module) => module.OptimusPrimePageComponent,
    ),
};
