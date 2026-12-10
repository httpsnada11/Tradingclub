import { ModuleManifest } from '../../shared/contracts/module';

export const GAMES_MANIFEST: ModuleManifest = {
  id: 'games',
  route: '/games',
  nameKey: 'module.games.name',
  descriptionKey: 'module.games.description',
  icon: 'gamepad',
  layout: 'app-shell-immersive',
  order: 19,
  enabled: true,
};
