import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { I18nService } from '../../shared/i18n/i18n.service';
import { HeaderComponent } from '../header/header.component';

@Component({
  selector: 'app-immersive-layout',
  standalone: true,
  imports: [RouterOutlet, HeaderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="immersive-layout">
      <a class="skip-link" href="#main-content">{{ i18n.t('header.skipToContent') }}</a>
      <app-header />
      <main id="main-content" class="immersive-main">
        <router-outlet />
      </main>
    </div>
  `,
  styles: [
    `
      .immersive-layout {
        display: flex;
        flex-direction: column;
        min-height: 100dvh;
        background: var(--bg-primary);
      }

      .immersive-main {
        display: flex;
        flex-direction: column;
        flex: 1;
        width: 100%;
        min-width: 0;
        min-height: 0;
        padding-bottom: var(--safe-bottom);
      }

      @media (min-width: 769px) {
        .immersive-layout {
          height: 100dvh;
          overflow: hidden;
        }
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
    `,
  ],
})
export class ImmersiveLayoutComponent {
  protected readonly i18n = inject(I18nService);
}
