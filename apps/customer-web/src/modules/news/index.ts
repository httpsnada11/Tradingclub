import { ModuleRegistration } from '../../shared/contracts/module';
import { NEWS_MANIFEST } from './news.manifest';

export { NEWS_MANIFEST } from './news.manifest';

export const newsRegistration: ModuleRegistration = {
  manifest: NEWS_MANIFEST,
  loadComponent: () =>
    import('./pages/news-page.component').then((module) => module.NewsPageComponent),
};
