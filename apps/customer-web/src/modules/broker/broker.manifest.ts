import { ModuleManifest } from '../../shared/contracts/module';

export const BROKER_MANIFEST: ModuleManifest = {
  id: 'broker',
  route: '/broker',
  nameKey: 'module.broker.name',
  descriptionKey: 'module.broker.description',
  icon: 'broker',
  layout: 'app-shell',
  order: 23,
  enabled: true,
};
