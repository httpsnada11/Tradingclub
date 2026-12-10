import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-social-trading-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="share"
      titleKey="module.social-trading.name"
      descriptionKey="module.social-trading.description"
    />
  `,
})
export class SocialTradingPageComponent {}
