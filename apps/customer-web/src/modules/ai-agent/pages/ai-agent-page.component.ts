import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-ai-agent-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="bot"
      titleKey="module.ai-agent.name"
      descriptionKey="module.ai-agent.description"
    />
  `,
})
export class AiAgentPageComponent {}
