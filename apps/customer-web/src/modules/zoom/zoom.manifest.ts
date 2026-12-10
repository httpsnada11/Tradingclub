import { ModuleManifest } from '../../shared/contracts/module';

export const ZOOM_MANIFEST: ModuleManifest = {
  id: 'zoom',
  route: '/zoom',
  nameKey: 'module.zoom.name',
  descriptionKey: 'module.zoom.description',
  icon: 'video',
  layout: 'app-shell',
  order: 12,
  enabled: true,
};
