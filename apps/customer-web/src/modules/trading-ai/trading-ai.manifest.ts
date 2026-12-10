import { ModuleManifest } from '../../shared/contracts/module';

export const TRADING_AI_MANIFEST: ModuleManifest = {
  id: 'trading-ai',
  name: 'Trading AI',
  icon: 'sparkles',
  route: '/trading-ai',
  layout: 'app-shell',
  requiredPermissions: [],
  enabled: true,
  description: 'Ask the assistant about setups and risk.',
};
