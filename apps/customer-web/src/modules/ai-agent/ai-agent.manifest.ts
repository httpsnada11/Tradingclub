import { ModuleManifest } from '../../shared/contracts/module';

export const AI_AGENT_MANIFEST: ModuleManifest = {
  id: 'ai-agent',
  route: '/ai-agent',
  nameKey: 'module.ai-agent.name',
  descriptionKey: 'module.ai-agent.description',
  icon: 'bot',
  layout: 'app-shell',
  order: 5,
  enabled: true,
};
