import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-market-analysis-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="trending-up"
      titleKey="module.market-analysis.name"
      descriptionKey="module.market-analysis.description"
    />
  `,
})
export class MarketAnalysisPageComponent {}
