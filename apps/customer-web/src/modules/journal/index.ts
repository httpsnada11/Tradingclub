import { ModuleRegistration } from '../../shared/contracts/module';
import { JOURNAL_MANIFEST } from './journal.manifest';

export { JOURNAL_MANIFEST } from './journal.manifest';

export const journalRegistration: ModuleRegistration = {
  manifest: JOURNAL_MANIFEST,
  loadComponent: () =>
    import('./pages/journal-page.component').then((module) => module.JournalPageComponent),
};
