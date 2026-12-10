import { ModuleRegistration } from '../../shared/contracts/module';
import { AI_AGENT_MANIFEST } from './ai-agent.manifest';

export { AI_AGENT_MANIFEST } from './ai-agent.manifest';

export const aiAgentRegistration: ModuleRegistration = {
  manifest: AI_AGENT_MANIFEST,
  loadComponent: () =>
    import('./pages/ai-agent-page.component').then((module) => module.AiAgentPageComponent),
};
