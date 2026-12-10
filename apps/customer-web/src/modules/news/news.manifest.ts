import { ModuleManifest } from '../../shared/contracts/module';

export const NEWS_MANIFEST: ModuleManifest = {
  id: 'news',
  route: '/news',
  nameKey: 'module.news.name',
  descriptionKey: 'module.news.description',
  icon: 'news',
  layout: 'app-shell',
  order: 6,
  enabled: true,
};
