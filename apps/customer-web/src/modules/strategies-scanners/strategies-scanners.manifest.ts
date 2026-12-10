import { ModuleManifest } from '../../shared/contracts/module';

export const STRATEGIES_SCANNERS_MANIFEST: ModuleManifest = {
  id: 'strategies-scanners',
  route: '/strategies-scanners',
  nameKey: 'module.strategies-scanners.name',
  descriptionKey: 'module.strategies-scanners.description',
  icon: 'radar',
  layout: 'app-shell',
  order: 22,
  enabled: true,
};
