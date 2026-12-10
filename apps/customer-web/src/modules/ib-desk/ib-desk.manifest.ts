import { ModuleManifest } from '../../shared/contracts/module';

export const IB_DESK_MANIFEST: ModuleManifest = {
  id: 'ib-desk',
  route: '/ib-desk',
  nameKey: 'module.ib-desk.name',
  descriptionKey: 'module.ib-desk.description',
  icon: 'briefcase',
  layout: 'app-shell',
  order: 9,
  permissions: ['ib-desk.access'],
  enabled: true,
};
