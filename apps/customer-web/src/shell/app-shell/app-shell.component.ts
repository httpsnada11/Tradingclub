import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { I18nService } from '../../shared/i18n/i18n.service';
import { ChatButtonComponent } from '../chat-button/chat-button.component';
import { FooterComponent } from '../footer/footer.component';
import { HeaderComponent } from '../header/header.component';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterOutlet, HeaderComponent, FooterComponent, ChatButtonComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="app-shell">
      <a class="skip-link" href="#main-content">{{ i18n.t('header.skipToContent') }}</a>
      <app-header />
      <main id="main-content" class="app-main">
        <router-outlet />
      </main>
      <app-footer />
      <app-chat-button />
    </div>
  `,
  styles: [
    `
      .app-shell {
        display: flex;
        flex-direction: column;
        min-height: 100dvh;
        background: var(--bg-primary);
      }

      .app-main {
        flex: 1;
        width: 100%;
        max-width: var(--shell-max-width);
        margin: 0 auto;
        padding: var(--space-6);
        padding-inline: max(var(--space-6), var(--safe-left)) max(var(--space-6), var(--safe-right));
        padding-bottom: calc(var(--space-6) + var(--safe-bottom));
      }

      .skip-link {
        position: absolute;
        inset-inline-start: var(--space-4);
        top: -60px;
        z-index: 100;
        padding: var(--space-2) var(--space-4);
        border-radius: var(--radius-sm);
        background: var(--accent);
        color: var(--bg-primary);
        font-size: var(--font-sm);
        font-weight: 600;
        text-decoration: none;
        transition: top 120ms ease;
      }

      .skip-link:focus {
        top: calc(var(--space-3) + var(--safe-top));
      }

      @media (max-width: 768px) {
        .app-main {
          padding: var(--space-4);
          padding-inline: max(var(--space-4), var(--safe-left)) max(var(--space-4), var(--safe-right));
          padding-bottom: calc(var(--space-6) + var(--safe-bottom));
        }
      }
    `,
  ],
})
export class AppShellComponent {
  protected readonly i18n = inject(I18nService);
}
