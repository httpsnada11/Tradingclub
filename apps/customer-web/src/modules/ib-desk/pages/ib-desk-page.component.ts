import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-ib-desk-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="briefcase"
      titleKey="module.ib-desk.name"
      descriptionKey="module.ib-desk.description"
    />
  `,
})
export class IbDeskPageComponent {}
