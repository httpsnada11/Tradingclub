import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-telegram-access-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="send"
      titleKey="module.telegram-access.name"
      descriptionKey="module.telegram-access.description"
    />
  `,
})
export class TelegramAccessPageComponent {}
