import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import {
  MarketSessionState,
  buildMarketSessionStates,
  durationParts,
  formatShortDuration,
} from './market-clock.utils';

const UPDATE_INTERVAL_MS = 30_000;

@Component({
  selector: 'app-market-clock',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './market-clock.component.html',
  styleUrl: './market-clock.component.css',
})
export class MarketClockComponent implements OnInit, OnDestroy {
  private readonly document = inject(DOCUMENT);
  private readonly i18n = inject(I18nService);

  private updateTimer?: ReturnType<typeof setInterval>;

  protected readonly now = signal(new Date());
  protected readonly sessions = computed(() => buildMarketSessionStates(this.now()));

  private readonly onVisibilityChange = (): void => {
    if (this.document.hidden) {
      this.stopUpdates();
      return;
    }

    this.now.set(new Date());
    this.startUpdates();
  };

  ngOnInit(): void {
    this.document.addEventListener('visibilitychange', this.onVisibilityChange);
    if (!this.document.hidden) this.startUpdates();
  }

  ngOnDestroy(): void {
    this.stopUpdates();
    this.document.removeEventListener('visibilitychange', this.onVisibilityChange);
  }

  protected t(key: string, params?: Record<string, string | number>): string {
    return this.i18n.t(key, params);
  }

  protected cityName(session: MarketSessionState): string {
    return this.i18n.t(session.cityKey);
  }

  protected statusText(session: MarketSessionState): string {
    const duration = this.shortDuration(session);
    if (session.status === 'open') {
      return this.i18n.t('marketClock.closesIn', { time: duration });
    }
    if (session.status === 'weekend') {
      return this.i18n.t('marketClock.opensMonday', { time: duration });
    }
    return this.i18n.t('marketClock.opensIn', { time: duration });
  }

  protected ariaLabel(session: MarketSessionState): string {
    const params = {
      city: this.cityName(session),
      time: session.localTime,
      duration: this.longDuration(session),
    };

    if (session.status === 'open') {
      return this.i18n.t('marketClock.aria.open', params);
    }
    if (session.status === 'weekend') {
      return this.i18n.t('marketClock.aria.weekend', params);
    }
    return this.i18n.t('marketClock.aria.closed', params);
  }

  private shortDuration(session: MarketSessionState): string {
    const target = session.status === 'open' ? session.closesAt : session.opensAt;
    return target ? formatShortDuration(target.getTime() - this.now().getTime()) : '0h 0m';
  }

  private longDuration(session: MarketSessionState): string {
    const target = session.status === 'open' ? session.closesAt : session.opensAt;
    const { hours, minutes } = durationParts(
      target ? target.getTime() - this.now().getTime() : 0,
    );
    return this.i18n.t('marketClock.durationLong', { hours, minutes });
  }

  private startUpdates(): void {
    if (this.updateTimer) return;
    this.updateTimer = setInterval(() => this.now.set(new Date()), UPDATE_INTERVAL_MS);
  }

  private stopUpdates(): void {
    if (this.updateTimer) clearInterval(this.updateTimer);
    this.updateTimer = undefined;
  }
}
