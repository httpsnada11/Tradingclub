import { ModuleRegistration } from '../../shared/contracts/module';
import { IB_DESK_MANIFEST } from './ib-desk.manifest';

export { IB_DESK_MANIFEST } from './ib-desk.manifest';

export const ibDeskRegistration: ModuleRegistration = {
  manifest: IB_DESK_MANIFEST,
  loadComponent: () =>
    import('./pages/ib-desk-page.component').then((module) => module.IbDeskPageComponent),
};
