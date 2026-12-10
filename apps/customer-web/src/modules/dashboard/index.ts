import { ModuleRegistration } from '../../shared/contracts/module';
import { DASHBOARD_MANIFEST } from './dashboard.manifest';

export { DASHBOARD_MANIFEST } from './dashboard.manifest';

export const dashboardRegistration: ModuleRegistration = {
  manifest: DASHBOARD_MANIFEST,
  loadComponent: () =>
    import('./pages/dashboard-page.component').then((module) => module.DashboardPageComponent),
};
