import { ModuleRegistration } from '../../shared/contracts/module';
import { GAMES_MANIFEST } from './games.manifest';

export { GAMES_MANIFEST } from './games.manifest';

export const gamesRegistration: ModuleRegistration = {
  manifest: GAMES_MANIFEST,
  loadComponent: () =>
    import('./pages/games-page.component').then((module) => module.GamesPageComponent),
};
