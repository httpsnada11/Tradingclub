import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { formatClock } from '../../../../shared/utils/date';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { formatRelativeTime } from '../../../../shared/utils/relative-time';
import { DashboardTicker } from '../../types/dashboard.types';

const CURRENCY_FLAGS: Record<string, string> = {
  USD: '🇺🇸',
  EUR: '🇪🇺',
  GBP: '🇬🇧',
  JPY: '🇯🇵',
  AUD: '🇦🇺',
  CAD: '🇨🇦',
  CHF: '🇨🇭',
  NZD: '🇳🇿',
  CNY: '🇨🇳',
  HKD: '🇭🇰',
  SGD: '🇸🇬',
  SEK: '🇸🇪',
  NOK: '🇳🇴',
  MXN: '🇲🇽',
  ZAR: '🇿🇦',
};

@Component({
  selector: 'app-ticker-strip',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './ticker-strip.component.html',
  styleUrl: './ticker-strip.component.css',
})
export class TickerStripComponent {
  protected readonly i18n = inject(I18nService);

  readonly ticker = input.required<DashboardTicker>();

  protected readonly paused = signal(false);
  protected readonly passes = [0, 1];

  protected clock(value: string): string {
    return formatClock(value, this.i18n.locale());
  }

  protected relative(value: string): string {
    return formatRelativeTime(value, new Date(), this.i18n.locale());
  }

  protected flag(currency: string): string {
    return CURRENCY_FLAGS[currency.toUpperCase()] ?? '🌐';
  }

  protected setPaused(value: boolean): void {
    this.paused.set(value);
  }
}
