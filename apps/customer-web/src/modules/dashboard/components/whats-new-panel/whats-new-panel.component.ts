import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { formatRelativeTime } from '../../../../shared/utils/relative-time';
import { FeedItem, SectionStatus } from '../../types/dashboard.types';

@Component({
  selector: 'app-whats-new-panel',
  standalone: true,
  imports: [RouterLink, SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './whats-new-panel.component.html',
  styleUrl: './whats-new-panel.component.css',
})
export class WhatsNewPanelComponent {
  protected readonly i18n = inject(I18nService);

  readonly items = input.required<FeedItem[]>();
  readonly status = input<SectionStatus>('ready');
  readonly hasMore = input(false);
  readonly loadingMore = input(false);
  readonly moreError = input(false);

  readonly loadMore = output<void>();
  readonly retry = output<void>();

  protected readonly skeletonRows = [0, 1, 2];

  protected relative(value: string): string {
    return formatRelativeTime(value, new Date(), this.i18n.locale());
  }

  protected isSafeUrl(url: string | null | undefined): boolean {
    if (!url) return false;
    try {
      const parsed = new URL(url);
      return parsed.protocol === 'http:' || parsed.protocol === 'https:';
    } catch {
      return false;
    }
  }
}
