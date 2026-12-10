import { ModuleManifest } from '../../shared/contracts/module';

export const DASHBOARD_MANIFEST: ModuleManifest = {
  id: 'dashboard',
  route: '/dashboard',
  nameKey: 'module.dashboard.name',
  descriptionKey: 'module.dashboard.description',
  icon: 'dashboard',
  layout: 'app-shell',
  order: 1,
  enabled: true,
};
