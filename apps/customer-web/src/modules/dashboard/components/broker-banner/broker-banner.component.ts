import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ModuleRegistry } from '../../../registry/module-registry';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { IconComponent } from '../../../../shared/ui/icon/icon.component';
import { BrokerStatus } from '../../types/dashboard.types';

@Component({
  selector: 'app-broker-banner',
  standalone: true,
  imports: [RouterLink, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="broker-banner" role="status">
      <div class="broker-message">
        <span class="broker-icon"><app-icon name="clock" [size]="18" /></span>
        <div>
          <p class="broker-title">
            {{ i18n.t('dashboard.broker.pendingTitle') }}
            @if (broker().brokerName) {
              <span class="broker-name">· {{ broker().brokerName }}</span>
            }
          </p>
          <p class="broker-sub">{{ broker().message }}</p>
        </div>
      </div>

      @if (accountLink(); as link) {
        <a class="broker-cta" [routerLink]="link">{{ i18n.t('dashboard.broker.openAccount') }}</a>
      }
    </section>
  `,
  styles: [
    `
      :host {
        display: block;
      }

      .broker-banner {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: var(--space-4);
        flex-wrap: wrap;
        padding: var(--space-3) var(--space-4);
        border-radius: var(--radius-md);
        border: 1px solid color-mix(in srgb, var(--warning) 40%, var(--border-subtle));
        background: color-mix(in srgb, var(--warning) 10%, var(--bg-surface));
      }

      .broker-message {
        display: flex;
        align-items: center;
        gap: var(--space-3);
        min-width: 0;
      }

      .broker-icon {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 36px;
        height: 36px;
        flex-shrink: 0;
        border-radius: var(--radius-sm);
        color: var(--warning);
        background: color-mix(in srgb, var(--warning) 18%, transparent);
      }

      .broker-title {
        margin: 0;
        font-size: var(--font-sm);
        font-weight: 700;
        color: var(--text-primary);
      }

      .broker-name {
        font-weight: 500;
        color: var(--text-secondary);
      }

      .broker-sub {
        margin: 2px 0 0;
        font-size: var(--font-xs);
        color: var(--text-secondary);
      }

      .broker-cta {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        min-height: 44px;
        padding: var(--space-2) var(--space-4);
        border-radius: var(--radius-sm);
        font-size: var(--font-sm);
        font-weight: 600;
        text-decoration: none;
        color: var(--bg-primary);
        background: var(--accent);
        white-space: nowrap;
        transition: background 140ms ease;
      }

      .broker-cta:hover {
        background: var(--accent-hover);
      }

      @media (max-width: 560px) {
        .broker-banner {
          flex-direction: column;
          align-items: stretch;
        }

        .broker-cta {
          width: 100%;
        }
      }
    `,
  ],
})
export class BrokerBannerComponent {
  private readonly registry = inject(ModuleRegistry);
  protected readonly i18n = inject(I18nService);

  readonly broker = input.required<BrokerStatus>();

  protected readonly accountLink = computed(() => this.registry.routeFor('broker'));
}
