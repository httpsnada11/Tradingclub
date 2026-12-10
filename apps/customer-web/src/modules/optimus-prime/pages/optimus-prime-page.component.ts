import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-optimus-prime-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="layers"
      titleKey="module.optimus-prime.name"
      descriptionKey="module.optimus-prime.description"
    />
  `,
})
export class OptimusPrimePageComponent {}
