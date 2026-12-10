import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-trading-ai-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="sparkles"
      titleKey="module.trading-ai.name"
      descriptionKey="module.trading-ai.pageDescription"
    />
  `,
})
export class TradingAiPageComponent {}
