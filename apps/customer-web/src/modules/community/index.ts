import { ModuleRegistration } from '../../shared/contracts/module';
import { COMMUNITY_MANIFEST } from './community.manifest';

export { COMMUNITY_MANIFEST } from './community.manifest';

export const communityRegistration: ModuleRegistration = {
  manifest: COMMUNITY_MANIFEST,
  loadComponent: () =>
    import('./pages/community-page.component').then((module) => module.CommunityPageComponent),
};
