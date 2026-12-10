import { ModuleManifest } from '../../shared/contracts/module';

export const FIRST_STEPS_MANIFEST: ModuleManifest = {
  id: 'first-steps',
  route: '/first-steps',
  nameKey: 'module.first-steps.name',
  descriptionKey: 'module.first-steps.description',
  icon: 'compass',
  layout: 'app-shell',
  order: 2,
  enabled: true,
};
