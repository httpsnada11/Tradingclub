import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, inject } from '@angular/core';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { SkeletonComponent } from '../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../shared/ui/state-message/state-message.component';
import { BrokerBannerComponent } from '../components/broker-banner/broker-banner.component';
import { FeatureCardsComponent } from '../components/feature-cards/feature-cards.component';
import { HeroCardComponent } from '../components/hero-card/hero-card.component';
import { MarketClockComponent } from '../components/market-clock/market-clock.component';
import { TickerStripComponent } from '../components/ticker-strip/ticker-strip.component';
import { UpcomingEventsComponent } from '../components/upcoming-events/upcoming-events.component';
import { WhatsNewPanelComponent } from '../components/whats-new-panel/whats-new-panel.component';
import { DashboardFacade } from '../hooks/dashboard.facade';

@Component({
  selector: 'app-dashboard-page',
  standalone: true,
  imports: [
    TickerStripComponent,
    BrokerBannerComponent,
    HeroCardComponent,
    MarketClockComponent,
    WhatsNewPanelComponent,
    UpcomingEventsComponent,
    FeatureCardsComponent,
    SkeletonComponent,
    StateMessageComponent,
  ],
  providers: [DashboardFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard-page.component.html',
  styleUrl: './dashboard-page.component.css',
})
export class DashboardPageComponent implements OnInit, OnDestroy {
  protected readonly facade = inject(DashboardFacade);
  protected readonly i18n = inject(I18nService);

  ngOnInit(): void {
    this.facade.load();
  }

  ngOnDestroy(): void {
    this.facade.dispose();
  }
}
