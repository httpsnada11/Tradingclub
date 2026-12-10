import { ModuleRegistration } from '../../shared/contracts/module';
import { EVENTS_MANIFEST } from './events.manifest';

export { EVENTS_MANIFEST } from './events.manifest';

export const eventsRegistration: ModuleRegistration = {
  manifest: EVENTS_MANIFEST,
  loadComponent: () =>
    import('./pages/events-page.component').then((module) => module.EventsPageComponent),
};
