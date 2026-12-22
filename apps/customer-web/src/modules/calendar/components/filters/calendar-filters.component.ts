import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { CalendarContentService } from '../../i18n/calendar-content.service';
import { CurrencyFilter, ImpactFilter } from '../../types/calendar.types';
import { flagFor } from '../../utils/calendar-event.utils';

@Component({
  selector: 'app-calendar-filters',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="filters">
      <div
        class="filter-group"
        role="group"
        [attr.aria-label]="content.t('calendar.filters.impact.aria')"
      >
        @for (option of impactOptions; track option) {
          <button
            type="button"
            class="chip impact-chip"
            [class.active]="impact() === option"
            [attr.aria-pressed]="impact() === option"
            (click)="impactChange.emit(option)"
          >
            @if (option !== 'all') {
              <span class="dot" [attr.data-impact]="option" aria-hidden="true"></span>
            }
            {{ impactLabel(option) }}
          </button>
        }
      </div>

      <div class="filter-group" role="group">
        <div class="currency-scroll" [attr.aria-label]="content.t('calendar.filters.currency.aria')">
          <button
            type="button"
            class="chip"
            [class.active]="currency() === 'all'"
            [attr.aria-pressed]="currency() === 'all'"
            (click)="currencyChange.emit('all')"
          >
            {{ content.t('calendar.filters.currency.all') }}
          </button>
          @for (option of currencies(); track option) {
            <button
              type="button"
              class="chip"
              [class.active]="currency() === option"
              [attr.aria-pressed]="currency() === option"
              (click)="currencyChange.emit(option)"
            >
              <span class="flag" aria-hidden="true">{{ flagFor(option) }}</span>
              {{ currencyLabel(option) }}
            </button>
          }
        </div>
      </div>
    </div>
  `,
  styles: [
    `
      :host {
        display: block;
        min-width: 0;
      }

      .filters {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: var(--space-3);
        flex-wrap: wrap;
        min-width: 0;
      }

      .filter-group {
        display: flex;
        align-items: center;
        gap: var(--space-2);
        min-width: 0;
        max-width: 100%;
      }

      .currency-scroll {
        display: flex;
        align-items: center;
        gap: var(--space-2);
        width: 100%;
        min-width: 0;
        max-width: 100%;
        overflow-x: auto;
        touch-action: pan-x;
        -webkit-overflow-scrolling: touch;
        padding: 2px;
        scrollbar-width: none;
        -ms-overflow-style: none;
        -webkit-mask-image: linear-gradient(
          to right,
          transparent 0,
          #000 12px,
          #000 calc(100% - 12px),
          transparent 100%
        );
        mask-image: linear-gradient(
          to right,
          transparent 0,
          #000 12px,
          #000 calc(100% - 12px),
          transparent 100%
        );
      }

      .currency-scroll::-webkit-scrollbar {
        display: none;
      }

      .chip {
        display: inline-flex;
        align-items: center;
        gap: var(--space-1);
        flex: 0 0 auto;
        min-height: 44px;
        padding: 0 var(--space-3);
        border-radius: var(--radius-pill);
        border: 1px solid var(--border-subtle);
        background: var(--bg-surface);
        color: var(--text-secondary);
        font-size: var(--font-sm);
        font-weight: 600;
        white-space: nowrap;
        cursor: pointer;
        transition:
          border-color 140ms ease,
          background 140ms ease,
          color 140ms ease;
      }

      .chip:hover {
        border-color: color-mix(in srgb, var(--accent) 40%, var(--border-subtle));
        color: var(--text-primary);
      }

      .chip:focus-visible {
        outline: 2px solid var(--accent);
        outline-offset: 2px;
      }

      .chip.active {
        border-color: color-mix(in srgb, var(--accent) 60%, var(--border-subtle));
        background: color-mix(in srgb, var(--accent) 16%, var(--bg-surface));
        color: var(--text-primary);
      }

      .dot {
        width: 7px;
        height: 7px;
        border-radius: 50%;
        background: var(--text-muted);
      }

      .dot[data-impact='high'] {
        background: var(--danger);
      }

      .dot[data-impact='medium'] {
        background: var(--warning);
      }

      .dot[data-impact='low'] {
        background: var(--info);
      }

      .flag {
        font-size: 14px;
        line-height: 1;
      }

      @media (max-width: 640px) {
        .filters {
          flex-direction: column;
          align-items: stretch;
        }

        .filter-group {
          align-self: stretch;
          width: 100%;
        }

        .currency-scroll {
          flex: 1;
          width: auto;
          max-width: none;
          padding: var(--space-1);
          margin: calc(var(--space-1) * -1);
          -webkit-mask-image: linear-gradient(
            to right,
            #000 0,
            #000 calc(100% - var(--space-4)),
            transparent 100%
          );
          mask-image: linear-gradient(
            to right,
            #000 0,
            #000 calc(100% - var(--space-4)),
            transparent 100%
          );
        }
      }
    `,
  ],
})
export class CalendarFiltersComponent {
  protected readonly content = inject(CalendarContentService);

  readonly impact = input.required<ImpactFilter>();
  readonly currency = input.required<CurrencyFilter>();
  readonly currencies = input.required<string[]>();

  readonly impactChange = output<ImpactFilter>();
  readonly currencyChange = output<CurrencyFilter>();

  protected readonly impactOptions: readonly ImpactFilter[] = ['all', 'high', 'medium', 'low'];

  protected impactLabel(option: ImpactFilter): string {
    return option === 'all'
      ? this.content.t('calendar.filters.impact.all')
      : this.content.impactLabel(option);
  }

  protected currencyLabel(currency: string): string {
    return currency === 'GLOBAL'
      ? this.content.t('calendar.filters.currency.global')
      : currency;
  }

  protected flagFor(currency: string): string {
    return flagFor(currency);
  }
}
