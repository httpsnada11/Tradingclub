import { ModuleManifest } from '../../shared/contracts/module';

export const DASHBOARD_MANIFEST: ModuleManifest = {
  id: 'dashboard',
  name: 'Dashboard',
  icon: 'dashboard',
  route: '/dashboard',
  layout: 'app-shell',
  requiredPermissions: [],
  enabled: true,
  description: 'News, calendar and your day at a glance.',
};
