import { ModuleManifest } from '../../shared/contracts/module';

export const LOYALTY_MANIFEST: ModuleManifest = {
  id: 'loyalty',
  route: '/loyalty',
  nameKey: 'module.loyalty.name',
  descriptionKey: 'module.loyalty.description',
  icon: 'gift',
  layout: 'app-shell',
  order: 10,
  permissions: ['loyalty.access'],
  enabled: true,
};
