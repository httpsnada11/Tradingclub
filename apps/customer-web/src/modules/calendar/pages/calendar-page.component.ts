import { ChangeDetectionStrategy, Component, OnInit, inject, viewChild } from '@angular/core';
import { AiDrawerStateService } from '../../../shared/ai/ai-drawer-state.service';
import { EventBus } from '../../../shared/events/event-bus';
import { SkeletonComponent } from '../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../shared/ui/state-message/state-message.component';
import { IconComponent } from '../../../shared/ui/icon/icon.component';
import { AiDayBriefComponent } from '../../dashboard/components/ai-day-brief/ai-day-brief.component';
import { CalendarFacade } from '../calendar.facade';
import { CalendarDateStripComponent } from '../components/date-strip/calendar-date-strip.component';
import { CalendarEventListComponent } from '../components/event-list/calendar-event-list.component';
import { CalendarFiltersComponent } from '../components/filters/calendar-filters.component';
import { CalendarNextImpactComponent } from '../components/next-impact/calendar-next-impact.component';
import { CalendarContentService } from '../i18n/calendar-content.service';
import { CalendarEvent, ContentLanguage } from '../types/calendar.types';
import { localDateKey } from '../utils/calendar-date.utils';

@Component({
  selector: 'app-calendar-page',
  standalone: true,
  imports: [
    CalendarNextImpactComponent,
    CalendarDateStripComponent,
    AiDayBriefComponent,
    CalendarFiltersComponent,
    CalendarEventListComponent,
    SkeletonComponent,
    StateMessageComponent,
    IconComponent,
  ],
  providers: [CalendarContentService, CalendarFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './calendar-page.component.html',
  styleUrl: './calendar-page.component.css',
})
export class CalendarPageComponent implements OnInit {
  private readonly eventBus = inject(EventBus);
  private readonly aiDrawer = inject(AiDrawerStateService);
  private readonly aiPanel = viewChild<AiDayBriefComponent>('aiPanel');

  protected readonly content = inject(CalendarContentService);
  protected readonly facade = inject(CalendarFacade);

  protected readonly languages: readonly ContentLanguage[] = ['en', 'es'];
  protected readonly skeletonTiles = [0, 1, 2, 3, 4, 5, 6, 7];
  protected readonly skeletonRows = [0, 1, 2, 3];

  ngOnInit(): void {
    this.facade.init();
  }

  protected onAnalyzeEvent(event: CalendarEvent): void {
    const dateIso = localDateKey(event.startsAtUtc, this.facade.timeZone);
    this.facade.selectDate(dateIso);
    this.aiPanel()?.analyzeEvent(dateIso, event.currency, event.title.en);
  }

  protected analyse(): void {
    const payload = this.facade.analysePayload();
    this.eventBus.publish('calendar.analyseRequested', payload);
    const currencyFilter = payload.currency !== 'all' ? payload.currency : undefined;
    this.aiDrawer.openWith({
      targetDate: payload.selectedDate,
      currencies: currencyFilter,
      symbol: currencyFilter === 'EUR' ? 'EURUSD' : currencyFilter === 'GBP' ? 'GBPUSD' : currencyFilter === 'JPY' ? 'USDJPY' : 'XAUUSD',
      question: `Analyze all scheduled ${currencyFilter ?? 'macro'} economic events on ${payload.selectedDate} and their market volatility risk.`,
      autoRun: true,
    });
  }
}
