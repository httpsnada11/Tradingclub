import { ModuleRegistration } from '../../shared/contracts/module';
import { FIRST_STEPS_MANIFEST } from './first-steps.manifest';

export { FIRST_STEPS_MANIFEST } from './first-steps.manifest';

export const firstStepsRegistration: ModuleRegistration = {
  manifest: FIRST_STEPS_MANIFEST,
  loadComponent: () =>
    import('./pages/first-steps-page.component').then((module) => module.FirstStepsPageComponent),
};
