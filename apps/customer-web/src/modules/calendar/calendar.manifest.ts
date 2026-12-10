import { ModuleManifest } from '../../shared/contracts/module';

export const CALENDAR_MANIFEST: ModuleManifest = {
  id: 'calendar',
  route: '/calendar',
  nameKey: 'module.calendar.name',
  descriptionKey: 'module.calendar.description',
  icon: 'calendar',
  layout: 'app-shell',
  order: 15,
  enabled: true,
};
