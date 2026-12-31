import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs';
import { ModuleRegistry } from '../../modules/registry/module-registry';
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
    <div class="app-shell" [class.app-shell--full]="fullBleed()">
      <a class="skip-link" href="#main-content">{{ i18n.t('header.skipToContent') }}</a>
      <app-header />
      <main id="main-content" class="app-main">
        <router-outlet />
      </main>
      @if (!hideFooter()) {
        <app-footer />
      }
      @defer (on idle) {
        <app-chat-button />
      }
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

      @media (min-width: 769px) {
        .app-shell--full {
          height: 100dvh;
          overflow: hidden;
        }
      }

      .app-shell--full .app-main {
        display: flex;
        flex-direction: column;
        min-height: 0;
        max-width: none;
        margin: 0;
        padding: 0;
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

        .app-shell--full .app-main {
          padding: 0;
        }
      }
    `,
  ],
})
export class AppShellComponent {
  protected readonly i18n = inject(I18nService);
  private readonly router = inject(Router);
  private readonly registry = inject(ModuleRegistry);

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  private readonly currentManifest = computed(() =>
    this.registry.currentForUrl(this.currentUrl()),
  );

  protected readonly fullBleed = computed(() => this.currentManifest()?.fullBleed === true);
  protected readonly hideFooter = computed(() => this.currentManifest()?.hideFooter === true);
}
