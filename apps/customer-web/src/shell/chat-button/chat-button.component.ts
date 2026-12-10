import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { I18nService } from '../../shared/i18n/i18n.service';
import { IconComponent } from '../../shared/ui/icon/icon.component';

@Component({
  selector: 'app-chat-button',
  standalone: true,
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (open()) {
      <div class="chat-popover" role="dialog" [attr.aria-label]="i18n.t('shell.chat.title')">
        <p class="chat-title">{{ i18n.t('shell.chat.title') }}</p>
        <p class="chat-body">{{ i18n.t('shell.chat.body') }}</p>
      </div>
    }

    <button
      type="button"
      class="chat-button touch-target"
      [class.open]="open()"
      [attr.aria-expanded]="open()"
      [attr.aria-label]="i18n.t(open() ? 'shell.chat.close' : 'shell.chat.open')"
      (click)="toggle()"
    >
      <app-icon [name]="open() ? 'close' : 'chat'" [size]="22" />
    </button>
  `,
  styles: [
    `
      :host {
        position: fixed;
        inset-inline-end: var(--space-6);
        bottom: calc(var(--space-6) + var(--safe-bottom));
        z-index: 45;
        display: flex;
        flex-direction: column;
        align-items: flex-end;
        gap: var(--space-3);
      }

      .chat-button {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 54px;
        height: 54px;
        border-radius: var(--radius-pill);
        border: 1px solid color-mix(in srgb, var(--accent) 55%, transparent);
        background: var(--accent);
        color: var(--bg-primary);
        cursor: pointer;
        box-shadow: var(--shadow-md);
        transition: transform 140ms ease, background 140ms ease;
      }

      .chat-button:hover {
        transform: translateY(-2px);
        background: var(--accent-hover);
      }

      .chat-button.open {
        background: var(--bg-elevated);
        color: var(--text-primary);
      }

      .chat-popover {
        max-width: min(260px, calc(100vw - var(--space-8)));
        padding: var(--space-4);
        border-radius: var(--radius-lg);
        border: 1px solid var(--border-subtle);
        background: var(--bg-surface);
        box-shadow: var(--shadow-md);
      }

      .chat-title {
        margin: 0 0 var(--space-1);
        font-size: var(--font-sm);
        font-weight: 700;
      }

      .chat-body {
        margin: 0;
        font-size: var(--font-xs);
        color: var(--text-secondary);
        line-height: 1.5;
      }

      @media (max-width: 768px) {
        :host {
          inset-inline-end: max(var(--space-4), var(--safe-right));
          bottom: calc(var(--space-4) + var(--safe-bottom));
        }
      }
    `,
  ],
})
export class ChatButtonComponent {
  protected readonly i18n = inject(I18nService);
  protected readonly open = signal(false);

  protected toggle(): void {
    this.open.update((value) => !value);
  }
}
