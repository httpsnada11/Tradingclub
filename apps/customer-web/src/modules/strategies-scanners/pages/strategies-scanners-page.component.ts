import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-strategies-scanners-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="radar"
      titleKey="module.strategies-scanners.name"
      descriptionKey="module.strategies-scanners.description"
    />
  `,
})
export class StrategiesScannersPageComponent {}
