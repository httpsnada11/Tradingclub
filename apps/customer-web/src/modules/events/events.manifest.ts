import { ModuleManifest } from '../../shared/contracts/module';

export const EVENTS_MANIFEST: ModuleManifest = {
  id: 'events',
  route: '/events',
  nameKey: 'module.events.name',
  descriptionKey: 'module.events.description',
  icon: 'ticket',
  layout: 'app-shell',
  order: 13,
  enabled: true,
};
