import { Injectable, computed, inject, signal } from '@angular/core';
import { EventBus } from '../../../shared/events/event-bus';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { NewsApiClient } from '../../news/api/news-api.client';
import { NewsItemDto } from '../../news/types/news.types';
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
  private readonly newsApi = inject(NewsApiClient);
  private readonly eventBus = inject(EventBus);
  private readonly i18n = inject(I18nService);

  private readonly feedPageSize = 6;
  private readonly newsPageSize = 5;
  private feedPage = 1;
  private newsCursor: string | null = null;
  private newsHasMore = false;
  private baseHasMore = false;
  private newsItems: FeedItem[] = [];
  private baseFeedItems: FeedItem[] = [];
  private refreshTimer: ReturnType<typeof setInterval> | null = null;
  private visibilityHandler: (() => void) | null = null;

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
    this.startNewsRefresh();
  }

  dispose(): void {
    this.stopNewsRefresh();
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
    this.newsCursor = null;
    this.newsHasMore = false;
    this.baseHasMore = false;
    this.newsItems = [];
    this.baseFeedItems = [];
    this.feedMoreError.set(false);
    this.feedState.set({ status: 'loading', data: [] });
    this.api.getFeed(1, this.feedPageSize).subscribe({
      next: (feed) => {
        this.baseFeedItems = feed.items;
        this.feedPage = feed.page;
        this.baseHasMore = feed.hasMore;
        this.feedState.set({ status: 'ready', data: this.composeFeed() });
        this.feedHasMore.set(this.baseHasMore);
        this.loadInitialNews();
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

    if (this.baseHasMore) {
      this.api.getFeed(this.feedPage + 1, this.feedPageSize).subscribe({
        next: (page) => {
          this.baseFeedItems = [...this.baseFeedItems, ...page.items];
          this.feedPage = page.page;
          this.baseHasMore = page.hasMore;
          this.feedState.set({ status: 'ready', data: this.composeFeed() });
          this.feedHasMore.set(this.baseHasMore || this.newsHasMore);
          this.loadingMore.set(false);
        },
        error: () => {
          this.loadingMore.set(false);
          this.feedMoreError.set(true);
        },
      });
      return;
    }

    if (!this.newsCursor || !this.newsHasMore) {
      this.loadingMore.set(false);
      this.feedHasMore.set(false);
      return;
    }

    this.newsApi.getItems({ cursor: this.newsCursor, limit: this.newsPageSize, lang: this.newsLang() }).subscribe({
      next: (page) => {
        const incoming = page.items.map((item) => this.toNewsFeedItem(item));
        const seen = new Set(this.newsItems.map((item) => item.id));
        this.newsItems = [...this.newsItems, ...incoming.filter((item) => !seen.has(item.id))];
        this.newsCursor = page.nextCursor ?? null;
        this.newsHasMore = !!page.nextCursor;
        this.feedState.set({ status: 'ready', data: this.composeFeed() });
        this.feedHasMore.set(this.newsHasMore);
        this.loadingMore.set(false);
      },
      error: () => {
        this.loadingMore.set(false);
        this.feedMoreError.set(true);
      },
    });
  }

  private loadInitialNews(): void {
    this.newsApi.getItems({ limit: this.newsPageSize, lang: this.newsLang() }).subscribe({
      next: (page) => {
        this.newsItems = page.items.map((item) => this.toNewsFeedItem(item));
        this.newsCursor = page.nextCursor ?? null;
        this.newsHasMore = !!page.nextCursor;
        if (this.feedState().status === 'ready') {
          this.feedState.set({ status: 'ready', data: this.composeFeed() });
          this.feedHasMore.set(this.baseHasMore || this.newsHasMore);
        }
      },
      error: () => {
        // Base feed remains visible; news is optional.
      },
    });
  }

  private refreshNews(): void {
    if (this.feedState().status !== 'ready') {
      return;
    }
    this.newsApi.getItems({ limit: this.newsPageSize, lang: this.newsLang() }).subscribe({
      next: (page) => {
        this.newsItems = page.items.map((item) => this.toNewsFeedItem(item));
        this.newsCursor = page.nextCursor ?? null;
        this.newsHasMore = !!page.nextCursor;
        if (this.feedState().status === 'ready') {
          this.feedState.set({ status: 'ready', data: this.composeFeed() });
          this.feedHasMore.set(this.baseHasMore || this.newsHasMore);
        }
      },
      error: () => {
        // Keep existing feed content on refresh failures.
      },
    });
  }

  private composeFeed(): FeedItem[] {
    return [...this.baseFeedItems, ...this.newsItems];
  }



  private toNewsFeedItem(item: NewsItemDto): FeedItem {
    return {
      id: `news-${item.id}`,
      type: 'news',
      title: item.title,
      subtitle: item.summary ?? '',
      occurredAt: item.publishedAtUtc,
      url: this.safeHttpUrl(item.url),
    };
  }

  private safeHttpUrl(url: string | null | undefined): string | null {
    if (!url) return null;
    try {
      const parsed = new URL(url);
      return parsed.protocol === 'http:' || parsed.protocol === 'https:' ? parsed.toString() : null;
    } catch {
      return null;
    }
  }

  private newsLang(): 'en' | 'es' {
    const lang = this.i18n.language() as string;
    return lang === 'es' ? 'es' : 'en';
  }

  private startNewsRefresh(): void {
    if (typeof window === 'undefined' || this.refreshTimer) {
      return;
    }
    this.refreshTimer = setInterval(() => {
      if (document.visibilityState === 'visible') {
        this.refreshNews();
      }
    }, 300000);
    this.visibilityHandler = () => {
      if (document.visibilityState === 'visible') {
        this.refreshNews();
      }
    };
    document.addEventListener('visibilitychange', this.visibilityHandler);
  }

  private stopNewsRefresh(): void {
    if (this.refreshTimer) {
      clearInterval(this.refreshTimer);
      this.refreshTimer = null;
    }
    if (this.visibilityHandler) {
      document.removeEventListener('visibilitychange', this.visibilityHandler);
      this.visibilityHandler = null;
    }
  }
}
