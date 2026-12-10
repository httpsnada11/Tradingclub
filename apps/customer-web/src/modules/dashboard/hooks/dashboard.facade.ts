import { Injectable, computed, inject, signal } from '@angular/core';
import { EventBus } from '../../../shared/events/event-bus';
import { DashboardApiClient } from '../api/dashboard-api.client';
import {
  DashboardSummary,
  DashboardTicker,
  FeedItem,
  SectionState,
  UpcomingEvent,
} from '../types/dashboard.types';

/**
 * Signal-based view model for the dashboard page. Each section has its own
 * state so one failing call never blanks the rest of the dashboard.
 */
@Injectable()
export class DashboardFacade {
  private readonly api = inject(DashboardApiClient);
  private readonly eventBus = inject(EventBus);

  private readonly feedPageSize = 6;
  private feedPage = 1;

  readonly summaryState = signal<SectionState<DashboardSummary>>({ status: 'loading', data: null });
  readonly tickerState = signal<SectionState<DashboardTicker>>({ status: 'loading', data: null });
  readonly feedState = signal<SectionState<FeedItem[]>>({ status: 'loading', data: [] });
  readonly eventsState = signal<SectionState<UpcomingEvent[]>>({ status: 'loading', data: [] });

  readonly loadingMore = signal(false);
  readonly feedHasMore = signal(false);
  readonly feedMoreError = signal(false);

  readonly summary = computed(() => this.summaryState().data);
  readonly ticker = computed(() => this.tickerState().data);
  readonly feed = computed(() => this.feedState().data ?? []);
  readonly upcomingEvents = computed(() => this.eventsState().data ?? []);

  load(): void {
    this.loadSummary();
    this.loadTicker();
    this.loadFeed();
    this.loadEvents();
  }

  loadSummary(): void {
    this.summaryState.update((state) => ({ ...state, status: 'loading' }));
    this.api.getSummary().subscribe({
      next: (summary) => this.summaryState.set({ status: 'ready', data: summary }),
      error: () => this.summaryState.set({ status: 'error', data: null }),
    });
  }

  loadTicker(): void {
    this.tickerState.update((state) => ({ ...state, status: 'loading' }));
    this.api.getTicker().subscribe({
      next: (ticker) => this.tickerState.set({ status: 'ready', data: ticker }),
      error: () => this.tickerState.set({ status: 'error', data: null }),
    });
  }

  loadFeed(): void {
    this.feedPage = 1;
    this.feedMoreError.set(false);
    this.feedState.set({ status: 'loading', data: [] });
    this.api.getFeed(1, this.feedPageSize).subscribe({
      next: (feed) => {
        this.feedState.set({ status: 'ready', data: feed.items });
        this.feedHasMore.set(feed.hasMore);
        this.feedPage = feed.page;
      },
      error: () => this.feedState.set({ status: 'error', data: null }),
    });
  }

  loadEvents(): void {
    this.eventsState.update((state) => ({ ...state, status: 'loading' }));
    this.api.getUpcomingEvents().subscribe({
      next: (response) => {
        this.eventsState.set({ status: 'ready', data: response.events });
        this.eventBus.publish('dashboard.loaded', { events: response.events.length });
      },
      error: () => this.eventsState.set({ status: 'error', data: null }),
    });
  }

  loadMoreFeed(): void {
    if (!this.feedHasMore() || this.loadingMore()) {
      return;
    }

    this.loadingMore.set(true);
    this.feedMoreError.set(false);

    this.api.getFeed(this.feedPage + 1, this.feedPageSize).subscribe({
      next: (page) => {
        this.feedState.update((state) => ({
          status: 'ready',
          data: [...(state.data ?? []), ...page.items],
        }));
        this.feedHasMore.set(page.hasMore);
        this.feedPage = page.page;
        this.loadingMore.set(false);
      },
      error: () => {
        this.loadingMore.set(false);
        this.feedMoreError.set(true);
      },
    });
  }
}
