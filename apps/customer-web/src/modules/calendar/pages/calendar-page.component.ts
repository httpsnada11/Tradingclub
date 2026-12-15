import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { EventBus } from '../../../shared/events/event-bus';
import { ModuleRegistry } from '../../registry/module-registry';
import { SkeletonComponent } from '../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../shared/ui/state-message/state-message.component';
import { IconComponent } from '../../../shared/ui/icon/icon.component';
import { CalendarFacade } from '../calendar.facade';
import { CalendarDateStripComponent } from '../components/date-strip/calendar-date-strip.component';
import { CalendarEventListComponent } from '../components/event-list/calendar-event-list.component';
import { CalendarFiltersComponent } from '../components/filters/calendar-filters.component';
import { CalendarNextImpactComponent } from '../components/next-impact/calendar-next-impact.component';
import { CalendarContentService } from '../i18n/calendar-content.service';
import { ContentLanguage } from '../types/calendar.types';

@Component({
  selector: 'app-calendar-page',
  standalone: true,
  imports: [
    CalendarNextImpactComponent,
    CalendarDateStripComponent,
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
  private readonly registry = inject(ModuleRegistry);
  private readonly router = inject(Router);

  protected readonly content = inject(CalendarContentService);
  protected readonly facade = inject(CalendarFacade);

  protected readonly languages: readonly ContentLanguage[] = ['en', 'es'];
  protected readonly skeletonTiles = [0, 1, 2, 3, 4, 5, 6, 7];
  protected readonly skeletonRows = [0, 1, 2, 3];

  ngOnInit(): void {
    this.facade.init();
  }

  protected analyse(): void {
    this.eventBus.publish('calendar.analyseRequested', this.facade.analysePayload());
    const route = this.registry.routeFor('trading-ai');
    if (route) {
      void this.router.navigateByUrl(route);
    }
  }
}
