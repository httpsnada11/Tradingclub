import { ModuleManifest } from '../../shared/contracts/module';

export const JOURNAL_MANIFEST: ModuleManifest = {
  id: 'journal',
  route: '/journal',
  nameKey: 'module.journal.name',
  descriptionKey: 'module.journal.description',
  icon: 'journal',
  layout: 'app-shell',
  order: 3,
  enabled: true,
};
