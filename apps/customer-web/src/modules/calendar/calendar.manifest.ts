import { ModuleManifest } from '../../shared/contracts/module';

export const CALENDAR_MANIFEST: ModuleManifest = {
  id: 'calendar',
  name: 'Calendar',
  icon: 'calendar',
  route: '/calendar',
  layout: 'app-shell',
  requiredPermissions: [],
  enabled: true,
  description: 'Economic events and club sessions.',
};
