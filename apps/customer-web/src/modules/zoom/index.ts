import { ModuleRegistration } from '../../shared/contracts/module';
import { ZOOM_MANIFEST } from './zoom.manifest';

export { ZOOM_MANIFEST } from './zoom.manifest';

export const zoomRegistration: ModuleRegistration = {
  manifest: ZOOM_MANIFEST,
  loadComponent: () =>
    import('./pages/zoom-page.component').then((module) => module.ZoomPageComponent),
};
