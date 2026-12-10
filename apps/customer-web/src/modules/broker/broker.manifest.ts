import { ModuleManifest } from '../../shared/contracts/module';

export const BROKER_MANIFEST: ModuleManifest = {
  id: 'broker',
  name: 'Broker',
  icon: 'broker',
  route: '/broker',
  layout: 'app-shell',
  requiredPermissions: [],
  enabled: true,
  description: 'Connect and verify your broker account.',
};
