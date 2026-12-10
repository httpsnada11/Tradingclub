import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ModuleRegistry } from '../../../registry/module-registry';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { IconComponent } from '../../../../shared/ui/icon/icon.component';
import { formatDateBlock, formatTimeOfDay } from '../../../../shared/utils/date';
import { SectionStatus, UpcomingEvent } from '../../types/dashboard.types';

@Component({
  selector: 'app-upcoming-events',
  standalone: true,
  imports: [RouterLink, IconComponent, SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './upcoming-events.component.html',
  styleUrl: './upcoming-events.component.css',
})
export class UpcomingEventsComponent {
  private readonly registry = inject(ModuleRegistry);
  protected readonly i18n = inject(I18nService);

  readonly events = input.required<UpcomingEvent[]>();
  readonly status = input<SectionStatus>('ready');

  readonly retry = output<void>();

  protected readonly skeletonRows = [0, 1, 2];
  protected readonly seeAllLink = computed(() => this.registry.routeFor('calendar') ?? '/');

  protected dateBlock(value: string) {
    return formatDateBlock(value, this.i18n.locale());
  }

  protected time(value: string): string {
    return formatTimeOfDay(value, this.i18n.locale());
  }

  protected modeLabel(mode: UpcomingEvent['mode']): string {
    return this.i18n.t(mode === 'online' ? 'dashboard.events.online' : 'dashboard.events.youtube');
  }

  protected actionLabel(event: UpcomingEvent): string {
    const label = event.actionLabel.toLowerCase();
    if (label === 'register') {
      return this.i18n.t('dashboard.events.action.register');
    }
    if (label === 'join') {
      return this.i18n.t('dashboard.events.action.join');
    }
    return event.actionLabel;
  }
}
