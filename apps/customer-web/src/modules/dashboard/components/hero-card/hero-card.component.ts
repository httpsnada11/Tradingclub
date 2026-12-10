import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { formatLongDate } from '../../../../shared/utils/date';
import { DashboardSummary } from '../../types/dashboard.types';
import { DottedGlobeComponent } from '../dotted-globe/dotted-globe.component';

@Component({
  selector: 'app-hero-card',
  standalone: true,
  imports: [DottedGlobeComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './hero-card.component.html',
  styleUrl: './hero-card.component.css',
})
export class HeroCardComponent {
  protected readonly i18n = inject(I18nService);

  readonly summary = input.required<DashboardSummary>();

  protected readonly dateLabel = computed(() => {
    this.i18n.language();
    return formatLongDate(this.summary().today, this.i18n.locale());
  });
}
