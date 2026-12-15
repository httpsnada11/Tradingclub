import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { IconComponent } from '../../../../shared/ui/icon/icon.component';
import { CalendarContentService } from '../../i18n/calendar-content.service';
import { CalendarDayTile } from '../../types/calendar.types';

@Component({
  selector: 'app-calendar-date-strip',
  standalone: true,
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="strip-shell" role="group" [attr.aria-label]="content.t('calendar.days.aria')">
      <button
        type="button"
        class="nav-btn"
        [attr.aria-label]="content.t('calendar.days.prev')"
        [disabled]="!canPrev()"
        (click)="scroll(-1)"
      >
        <app-icon name="chevron-left" [size]="18" />
      </button>

      <div class="strip" #scroller (scroll)="updateScrollState()">
        @for (tile of tiles(); track tile.date; let index = $index) {
          <button
            type="button"
            class="tile"
            [class.selected]="tile.date === selected()"
            [class.today]="tile.isToday"
            [class.weekend]="tile.isWeekend"
            [attr.aria-pressed]="tile.date === selected()"
            [attr.aria-label]="tileAria(tile)"
            (click)="choose(tile.date)"
            (keydown)="onTileKeydown($event, index)"
          >
            <span class="weekday" aria-hidden="true">{{ tile.weekdayLabel }}</span>
            <span class="day" aria-hidden="true">{{ tile.dayNumber }}</span>
            @if (tile.isToday) {
              <span class="today-mark" aria-hidden="true"></span>
            }
            <span class="impact-counts" aria-hidden="true">
              @if (tile.counts.high > 0) {
                <span class="impact-count" data-impact="high">{{ tile.counts.high }}</span>
              }
              @if (tile.counts.medium > 0) {
                <span class="impact-count" data-impact="medium">{{ tile.counts.medium }}</span>
              }
              @if (tile.counts.low > 0) {
                <span class="impact-count" data-impact="low">{{ tile.counts.low }}</span>
              }
            </span>
          </button>
        }
      </div>

      <button
        type="button"
        class="nav-btn"
        [attr.aria-label]="content.t('calendar.days.next')"
        [disabled]="!canNext()"
        (click)="scroll(1)"
      >
        <app-icon name="chevron-right" [size]="18" />
      </button>
    </div>
  `,
  styles: [
    `
      :host {
        display: block;
        min-width: 0;
      }

      .strip-shell {
        display: flex;
        align-items: stretch;
        gap: var(--space-2);
        min-width: 0;
      }

      .nav-btn {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        flex: 0 0 44px;
        min-height: 44px;
        border-radius: var(--radius-md);
        border: 1px solid var(--border-subtle);
        background: var(--bg-surface);
        color: var(--text-secondary);
        cursor: pointer;
      }

      .nav-btn:hover:not(:disabled) {
        border-color: color-mix(in srgb, var(--accent) 45%, var(--border-subtle));
        color: var(--accent);
      }

      .nav-btn:disabled {
        opacity: 0.35;
        cursor: default;
      }

      .strip {
        display: flex;
        gap: var(--space-2);
        flex: 1;
        min-width: 0;
        overflow-x: auto;
        scroll-snap-type: x mandatory;
        scrollbar-width: none;
        -ms-overflow-style: none;
        padding-block: 2px;
      }

      .strip::-webkit-scrollbar {
        display: none;
      }

      .tile {
        position: relative;
        display: flex;
        flex-direction: column;
        align-items: center;
        gap: 2px;
        flex: 0 0 auto;
        min-inline-size: 54px;
        min-height: 64px;
        padding: var(--space-1) var(--space-2) var(--space-2);
        border-radius: var(--radius-md);
        border: 1px solid var(--border-subtle);
        background: var(--bg-surface);
        color: var(--text-secondary);
        cursor: pointer;
        scroll-snap-align: start;
        transition:
          border-color 140ms ease,
          background 140ms ease,
          color 140ms ease;
      }

      .tile:hover {
        border-color: color-mix(in srgb, var(--accent) 40%, var(--border-subtle));
      }

      .tile.weekend .weekday {
        color: var(--text-muted);
      }

      .tile.today {
        border-color: color-mix(in srgb, var(--accent) 45%, var(--border-subtle));
      }

      .tile.selected {
        border-color: var(--accent);
        background: color-mix(in srgb, var(--accent) 16%, var(--bg-surface));
        color: var(--text-primary);
      }

      .tile:focus-visible {
        outline: 2px solid var(--accent);
        outline-offset: 2px;
      }

      .weekday {
        font-size: 10px;
        font-weight: 700;
        letter-spacing: 0.06em;
        text-transform: uppercase;
        color: var(--text-muted);
      }

      .day {
        font-size: var(--font-lg);
        font-weight: 700;
        line-height: 1.1;
        font-variant-numeric: tabular-nums;
        color: var(--text-primary);
      }

      .today-mark {
        width: 4px;
        height: 4px;
        border-radius: 50%;
        background: var(--accent);
      }

      .impact-counts {
        display: flex;
        align-items: center;
        gap: 3px;
        min-height: 12px;
      }

      .impact-count {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        min-width: 12px;
        height: 12px;
        padding: 0 2px;
        border-radius: 3px;
        font-size: 8px;
        font-weight: 700;
        font-variant-numeric: tabular-nums;
        line-height: 1;
      }

      .impact-count[data-impact='high'] {
        color: var(--danger);
        background: color-mix(in srgb, var(--danger) 18%, transparent);
      }

      .impact-count[data-impact='medium'] {
        color: var(--warning);
        background: color-mix(in srgb, var(--warning) 18%, transparent);
      }

      .impact-count[data-impact='low'] {
        color: var(--info);
        background: color-mix(in srgb, var(--info) 18%, transparent);
      }
    `,
  ],
})
export class CalendarDateStripComponent implements AfterViewInit {
  private readonly i18n = inject(I18nService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');

  protected readonly content = inject(CalendarContentService);

  readonly tiles = input.required<CalendarDayTile[]>();
  readonly selected = input.required<string>();

  readonly select = output<string>();

  protected readonly canPrev = signal(false);
  protected readonly canNext = signal(true);
  private readonly resizeHandler = (): void => this.updateScrollState();

  ngAfterViewInit(): void {
    this.updateScrollState();
    this.scrollSelectedIntoView(this.selected());
    window.addEventListener('resize', this.resizeHandler, { passive: true });
    this.destroyRef.onDestroy(() =>
      window.removeEventListener('resize', this.resizeHandler),
    );
  }

  protected choose(date: string): void {
    this.select.emit(date);
    this.scrollSelectedIntoView(date);
  }

  protected onTileKeydown(event: KeyboardEvent, index: number): void {
    const rtl = this.i18n.dir() === 'rtl';
    let target = index;

    if (event.key === 'ArrowLeft') {
      target = rtl ? index + 1 : index - 1;
    } else if (event.key === 'ArrowRight') {
      target = rtl ? index - 1 : index + 1;
    } else if (event.key === 'Home') {
      target = 0;
    } else if (event.key === 'End') {
      target = this.tiles().length - 1;
    } else {
      return;
    }

    event.preventDefault();
    const clamped = Math.min(Math.max(target, 0), this.tiles().length - 1);
    const button = this.tileButtons()[clamped];
    if (button) {
      button.focus();
      button.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'center' });
    }
    const tile = this.tiles()[clamped];
    if (tile) {
      this.select.emit(tile.date);
    }
  }

  protected scroll(direction: -1 | 1): void {
    const element = this.scroller()?.nativeElement;
    if (!element) {
      return;
    }
    const rtl = this.i18n.dir() === 'rtl';
    const amount = Math.max(180, element.clientWidth * 0.8);
    element.scrollBy({ left: direction * amount * (rtl ? -1 : 1), behavior: 'smooth' });
  }

  protected updateScrollState(): void {
    const element = this.scroller()?.nativeElement;
    if (!element) {
      return;
    }
    const max = element.scrollWidth - element.clientWidth;
    const position = Math.abs(element.scrollLeft);
    this.canPrev.set(position > 2);
    this.canNext.set(position < max - 2);
  }

  protected tileAria(tile: CalendarDayTile): string {
    const total = tile.counts.low + tile.counts.medium + tile.counts.high;
    const label = this.content.t('calendar.tile.aria', {
      weekday: tile.weekdayLabel,
      day: tile.dayNumber,
      count: total,
    });
    return tile.isToday ? `${this.content.t('calendar.today')} · ${label}` : label;
  }

  private scrollSelectedIntoView(date: string): void {
    queueMicrotask(() => {
      const button = this.tileButtons().find(
        (candidate) => candidate.dataset['date'] === date,
      );
      button?.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'center' });
      this.updateScrollState();
    });
  }

  private tileButtons(): HTMLButtonElement[] {
    const element = this.scroller()?.nativeElement;
    if (!element) {
      return [];
    }
    return Array.from(element.querySelectorAll<HTMLButtonElement>('button.tile'));
  }
}
