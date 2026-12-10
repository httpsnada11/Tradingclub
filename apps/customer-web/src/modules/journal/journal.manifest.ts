import { ModuleManifest } from '../../shared/contracts/module';

export const JOURNAL_MANIFEST: ModuleManifest = {
  id: 'journal',
  name: 'Journal',
  icon: 'journal',
  route: '/journal',
  layout: 'app-shell',
  requiredPermissions: [],
  enabled: true,
  description: 'Log trades and review your performance.',
};
