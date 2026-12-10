import { ModuleManifest } from '../../shared/contracts/module';

export const COMMUNITY_MANIFEST: ModuleManifest = {
  id: 'community',
  route: '/community',
  nameKey: 'module.community.name',
  descriptionKey: 'module.community.description',
  icon: 'users',
  layout: 'app-shell',
  order: 7,
  enabled: true,
};
