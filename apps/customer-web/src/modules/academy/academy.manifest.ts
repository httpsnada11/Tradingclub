import { ModuleManifest } from '../../shared/contracts/module';

export const ACADEMY_MANIFEST: ModuleManifest = {
  id: 'academy',
  route: '/academy',
  nameKey: 'module.academy.name',
  descriptionKey: 'module.academy.description',
  icon: 'graduation-cap',
  layout: 'app-shell',
  order: 18,
  enabled: true,
};
