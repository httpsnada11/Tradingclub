import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { EventBus } from '../../../shared/events/event-bus';
import { NewsApiClient } from '../../news/api/news-api.client';
import { DashboardApiClient } from '../api/dashboard-api.client';
import { DashboardFacade } from './dashboard.facade';

describe('DashboardFacade feed news integration', () => {
  let api: jasmine.SpyObj<DashboardApiClient>;
  let newsApi: jasmine.SpyObj<NewsApiClient>;

  beforeEach(() => {
    api = jasmine.createSpyObj<DashboardApiClient>('DashboardApiClient', ['getSummary', 'getTicker', 'getFeed', 'getUpcomingEvents']);
    newsApi = jasmine.createSpyObj<NewsApiClient>('NewsApiClient', ['getItems', 'getCategories', 'getNewCount', 'getSaved', 'save', 'unsave']);

    api.getSummary.and.returnValue(throwError(() => new Error('x')));
    api.getTicker.and.returnValue(throwError(() => new Error('x')));
    api.getUpcomingEvents.and.returnValue(of({ events: [] } as any));
    api.getFeed.and.returnValue(of({
      items: [
        { id: 'c1', type: 'calendar', title: 'CPI', subtitle: 'USD', occurredAt: '2026-12-19T10:00:00Z' },
        { id: 'n1', type: 'notification', title: 'Note', subtitle: 'hi', occurredAt: '2026-12-19T09:00:00Z' },
      ],
      page: 1, pageSize: 6, total: 2, hasMore: false,
    } as any));

    TestBed.configureTestingModule({
      providers: [
        DashboardFacade,
        EventBus,
        I18nService,
        { provide: DashboardApiClient, useValue: api },
        { provide: NewsApiClient, useValue: newsApi },
      ],
    });
  });

  it('appends up to 5 news rows after existing items and keeps them when news refresh fails later', () => {
    newsApi.getItems.and.returnValue(of({
      items: [
        { id: 'a', title: 'A', summary: 's', url: 'https://example.com/a', publishedAtUtc: '2026-12-19T08:00:00Z' },
      ],
      nextCursor: null,
    } as any));

    const facade = TestBed.inject(DashboardFacade);
    facade.loadFeed();

    expect(facade.feed().map(i => i.type)).toEqual(['calendar', 'notification', 'news']);
    expect(facade.feed()[2].url).toBe('https://example.com/a');

    newsApi.getItems.and.returnValue(throwError(() => new Error('boom')));
    (facade as any).refreshNews();

    expect(facade.feed().length).toBe(3);
    expect(facade.feed()[0].id).toBe('c1');
  });

  it('keeps base feed visible when initial news request fails', () => {
    newsApi.getItems.and.returnValue(throwError(() => new Error('boom')));

    const facade = TestBed.inject(DashboardFacade);
    facade.loadFeed();

    expect(facade.feedState().status).toBe('ready');
    expect(facade.feed().map(i => i.type)).toEqual(['calendar', 'notification']);
    expect(facade.feedHasMore()).toBe(false);
  });

  it('loads more news after base feed is exhausted', () => {
    api.getFeed.and.returnValue(of({
      items: [{ id: 'c1', type: 'calendar', title: 'CPI', subtitle: 'USD', occurredAt: '2026-12-19T10:00:00Z' }],
      page: 1, pageSize: 6, total: 1, hasMore: false,
    } as any));
    newsApi.getItems.and.returnValues(
      of({ items: [{ id: 'a', title: 'A', summary: null, url: 'https://example.com/a', publishedAtUtc: '2026-12-19T08:00:00Z' }], nextCursor: 'cursor-2' } as any),
      of({ items: [{ id: 'b', title: 'B', summary: 's', url: 'javascript:alert(1)', publishedAtUtc: '2026-12-19T07:00:00Z' }], nextCursor: null } as any),
    );

    const facade = TestBed.inject(DashboardFacade);
    facade.loadFeed();
    expect(facade.feedHasMore()).toBe(true);

    facade.loadMoreFeed();

    expect(facade.feed().map(i => i.id)).toEqual(['c1', 'news-a', 'news-b']);
    expect(facade.feed()[2].url).toBeNull();
    expect(facade.feedHasMore()).toBe(false);
  });
});
