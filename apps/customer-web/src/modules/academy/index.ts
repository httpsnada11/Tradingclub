import { ModuleRegistration } from '../../shared/contracts/module';
import { ACADEMY_MANIFEST } from './academy.manifest';

export { ACADEMY_MANIFEST } from './academy.manifest';

export const academyRegistration: ModuleRegistration = {
  manifest: ACADEMY_MANIFEST,
  loadComponent: () =>
    import('./pages/academy-page.component').then((module) => module.AcademyPageComponent),
};
