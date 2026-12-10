import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { IconComponent, IconName } from '../icon/icon.component';

@Component({
  selector: 'app-state-message',
  standalone: true,
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="state-message" [class.error]="tone() === 'error'" [attr.role]="tone() === 'error' ? 'alert' : 'status'">
      <span class="state-icon">
        <app-icon [name]="icon()" [size]="20" />
      </span>
      <div class="state-text">
        <p class="state-title">{{ title() }}</p>
        @if (message()) {
          <p class="state-body">{{ message() }}</p>
        }
      </div>
      @if (actionLabel()) {
        <button type="button" class="state-action" (click)="action.emit()">{{ actionLabel() }}</button>
      }
    </div>
  `,
  styles: [
    `
      :host {
        display: block;
      }

      .state-message {
        display: flex;
        align-items: center;
        gap: var(--space-3);
        flex-wrap: wrap;
        padding: var(--space-4);
        border-radius: var(--radius-md);
        border: 1px solid var(--border-subtle);
        background: var(--bg-surface);
        color: var(--text-secondary);
      }

      .state-message.error {
        border-color: color-mix(in srgb, var(--danger) 40%, var(--border-subtle));
        background: color-mix(in srgb, var(--danger) 8%, var(--bg-surface));
      }

      .state-icon {
        display: inline-flex;
        color: var(--accent);
      }

      .state-message.error .state-icon {
        color: var(--danger);
      }

      .state-text {
        flex: 1;
        min-width: 0;
      }

      .state-title {
        margin: 0;
        font-size: var(--font-sm);
        font-weight: 600;
        color: var(--text-primary);
      }

      .state-body {
        margin: var(--space-1) 0 0;
        font-size: var(--font-xs);
        color: var(--text-muted);
      }

      .state-action {
        min-height: 44px;
        padding: 0 var(--space-4);
        border-radius: var(--radius-sm);
        border: 1px solid color-mix(in srgb, var(--accent) 45%, var(--border-subtle));
        background: color-mix(in srgb, var(--accent) 12%, transparent);
        color: var(--accent);
        font-size: var(--font-sm);
        font-weight: 600;
        cursor: pointer;
      }
    `,
  ],
})
export class StateMessageComponent {
  readonly title = input.required<string>();
  readonly message = input('');
  readonly actionLabel = input('');
  readonly icon = input<IconName>('alert');
  readonly tone = input<'error' | 'empty'>('empty');

  readonly action = output<void>();
}
