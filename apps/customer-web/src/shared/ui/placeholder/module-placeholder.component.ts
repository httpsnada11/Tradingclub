import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';
import { IconComponent, IconName } from '../icon/icon.component';

@Component({
  selector: 'app-module-placeholder',
  standalone: true,
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="placeholder">
      <div class="placeholder-card">
        <span class="placeholder-icon">
          <app-icon [name]="icon()" [size]="30" />
        </span>
        <h1>{{ i18n.t(titleKey()) }}</h1>
        <p>{{ i18n.t(descriptionKey()) }}</p>
        <span class="placeholder-note">{{ i18n.t('common.placeholderNote') }}</span>
      </div>
    </section>
  `,
  styles: [
    `
      :host {
        display: block;
        padding: var(--space-7) var(--space-4);
      }

      .placeholder {
        max-width: 640px;
        margin: 0 auto;
        width: 100%;
      }

      .placeholder-card {
        background: var(--bg-surface);
        border: 1px solid var(--border-subtle);
        border-radius: var(--radius-lg);
        padding: clamp(var(--space-5), 6vw, var(--space-8));
        text-align: center;
        box-shadow: var(--shadow-md);
      }

      .placeholder-icon {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 64px;
        height: 64px;
        border-radius: var(--radius-lg);
        margin-bottom: var(--space-4);
        color: var(--accent);
        background: color-mix(in srgb, var(--accent) 16%, transparent);
        border: 1px solid color-mix(in srgb, var(--accent) 35%, transparent);
      }

      h1 {
        margin: 0 0 var(--space-3);
        font-size: var(--font-2xl);
      }

      p {
        margin: 0 0 var(--space-5);
        color: var(--text-secondary);
        line-height: 1.6;
      }

      .placeholder-note {
        font-size: var(--font-xs);
        color: var(--text-muted);
        text-transform: uppercase;
        letter-spacing: 0.08em;
      }
    `,
  ],
})
export class ModulePlaceholderComponent {
  protected readonly i18n = inject(I18nService);

  readonly titleKey = input.required<string>();
  readonly descriptionKey = input.required<string>();
  readonly icon = input.required<IconName>();
}
