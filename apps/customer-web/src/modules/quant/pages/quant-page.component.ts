import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-quant-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="sigma"
      titleKey="module.quant.name"
      descriptionKey="module.quant.description"
    />
  `,
})
export class QuantPageComponent {}
