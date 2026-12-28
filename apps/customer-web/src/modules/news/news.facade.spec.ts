import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { I18nService } from '../../shared/i18n/i18n.service';
import { NewsFacade } from './hooks/news.facade';
import { NewsItemDto } from './types/news.types';

const item = (over: Partial<NewsItemDto> = {}): NewsItemDto => ({
  id: over.id ?? 'n1',
  sourceName: 'Reuters',
  sourceHandle: 'reuters',
  title: over.title ?? 'Headline',
  titleEn: over.title ?? 'Headline',
  titleEs: null,
  url: 'https://example.com/1',
  imageUrl: null,
  publishedAtUtc: over.publishedAtUtc ?? '2026-12-17T10:00:00.000Z',
  category: over.category ?? 'markets',
  tickers: over.tickers ?? ['SPX'],
  saved: over.saved ?? false,
});

describe('NewsFacade', () => {
  let facade: NewsFacade;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [NewsFacade, I18nService, provideHttpClient(), provideHttpClientTesting()],
    });
    facade = TestBed.inject(NewsFacade);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    // drain any pending new-count polling triggered by interval ticks
    try {
      http.match(r => r.url.includes('/news/new-count')).forEach(r => r.flush({ count: 0 }));
    } catch {}
    facade.dispose();
    http.verify();
  });

  function flushInit(items: NewsItemDto[] = [item()], categories: any[] = [{ id: 'forex', labelKey: 'news.category.forex' }]) {
    const p = facade.init(false);
    http.expectOne(r => r.url.endsWith('/news/categories')).flush(categories);
    http.expectOne(r => r.url.endsWith('/news/items')).flush({ items, nextCursor: null });
    return p;
  }

  function drainNewCount() {
    http.match(r => r.url.includes('/news/new-count')).forEach(r => r.flush({ count: 0 }));
  }

  it('loads categories and feed', fakeAsync(async () => {
    const p = flushInit([item()], [{ id: 'crypto', labelKey: 'news.category.crypto' }]);
    tick();
    await p;
    expect(facade.status()).toBe('ready');
    expect(facade.items().length).toBe(1);
    expect(facade.categories()[0].id).toBe('crypto');
  }));

  it('shows empty state when feed is empty', fakeAsync(async () => {
    const p = flushInit([]);
    tick();
    await p;
    expect(facade.status()).toBe('ready');
    expect(facade.items()).toEqual([]);
  }));

  it('surfaces error state and allows retry', fakeAsync(async () => {
    const p = facade.init(false);
    http.expectOne(r => r.url.endsWith('/news/categories')).flush([]);
    http.expectOne(r => r.url.endsWith('/news/items')).flush({}, { status: 500, statusText: 'err' });
    tick();
    await p;
    expect(facade.status()).toBe('error');

    const retry = facade.reload();
    http.expectOne(r => r.url.endsWith('/news/items')).flush({ items: [item()], nextCursor: null });
    tick();
    await retry;
    expect(facade.status()).toBe('ready');
    expect(facade.items().length).toBe(1);
  }));

  it('filters by tab/category and refetches', fakeAsync(async () => {
    const p = flushInit();
    tick(); await p;

    const p2 = (facade.setTab('forex'), Promise.resolve());
    // setTab triggers reload()
    const req = http.expectOne(r => r.url.endsWith('/news/items'));
    expect(req.request.params.get('category')).toBe('forex');
    req.flush({ items: [item({ id: 'fx1', category: 'forex' })], nextCursor: null });
    tick();
    expect(facade.activeTab()).toBe('forex');
    expect(facade.items()[0].id).toBe('fx1');
    drainNewCount();
  }));

  it('debounces search and sends q param', fakeAsync(async () => {
    const p = flushInit();
    tick(); await p;

    facade.onSearchInput('EURUSD');
    // no request yet
    http.expectNone(r => r.url.endsWith('/news/items') && r.params.get('q') === 'EURUSD');
    tick(299);
    http.expectNone(r => r.url.endsWith('/news/items') && r.params.get('q') === 'EURUSD');
    tick(1);
    const req = http.expectOne(r => r.url.endsWith('/news/items'));
    expect(req.request.params.get('q')).toBe('EURUSD');
    req.flush({ items: [item({ id: 's1', title: 'EURUSD moves' })], nextCursor: null });
    tick();
    expect(facade.items()[0].id).toBe('s1');
  }));

  it('optimistically saves and rolls back on error', fakeAsync(async () => {
    const p = flushInit([item({ id: 'n1', saved: false })]);
    tick(); await p;

    const toggle = facade.toggleSave(facade.items()[0]);
    expect(facade.items()[0].saved).toBeTrue(); // optimistic
    const req = http.expectOne(r => r.url.endsWith('/news/saved/n1') && r.method === 'PUT');
    req.flush({}, { status: 500, statusText: 'err' });
    tick(); await toggle;
    expect(facade.items()[0].saved).toBeFalse(); // rolled back
    expect(facade.toast()).toBeTruthy();
    drainNewCount();
  }));

  it('loads new posts by reloading top (does not insert under reader)', fakeAsync(async () => {
    const first = [item({ id: 'old', publishedAtUtc: '2026-12-17T09:00:00.000Z' })];
    const p = flushInit(first);
    tick(); await p;

    // simulate pill count appearing
    facade.newCount.set(2);
    // items remain unchanged before click/load
    expect(facade.items().map(i => i.id)).toEqual(['old']);

    const lp = facade.loadNewPosts();
    const req = http.expectOne(r => r.url.endsWith('/news/items'));
    const fresh = [item({ id: 'new1', publishedAtUtc: '2026-12-17T10:05:00.000Z' }), item({ id: 'old', publishedAtUtc: '2026-12-17T09:00:00.000Z' })];
    req.flush({ items: fresh, nextCursor: null });
    tick(); await lp;

    // replaced list (fresh on top), not inserted under reader; old still present after
    expect(facade.items().map(i => i.id)).toEqual(['new1', 'old']);
    expect(facade.newCount()).toBe(0);
    drainNewCount();
  }));
});
