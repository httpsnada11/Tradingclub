import { ModuleRegistration } from '../../shared/contracts/module';
import { CALENDAR_MANIFEST } from './calendar.manifest';

export { CALENDAR_MANIFEST } from './calendar.manifest';

export const calendarRegistration: ModuleRegistration = {
  manifest: CALENDAR_MANIFEST,
  loadComponent: () =>
    import('./pages/calendar-page.component').then((module) => module.CalendarPageComponent),
};
