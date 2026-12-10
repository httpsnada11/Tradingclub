import { ModuleManifest } from '../../shared/contracts/module';

export const QUANT_MANIFEST: ModuleManifest = {
  id: 'quant',
  route: '/quant',
  nameKey: 'module.quant.name',
  descriptionKey: 'module.quant.description',
  icon: 'sigma',
  layout: 'app-shell-immersive',
  order: 11,
  enabled: true,
};
