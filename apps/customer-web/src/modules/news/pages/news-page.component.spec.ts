import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { EventBus } from '../../../shared/events/event-bus';
import { newsTranslations } from '../i18n/news.translations';
import { ModuleRegistry } from '../../registry/module-registry';
import { NewsFacade } from '../hooks/news.facade';
import { NewsPageComponent } from './news-page.component';

class FakeFacade {
  lang = jasmine.createSpy('lang').and.returnValue('en');
  query = jasmine.createSpy('query').and.returnValue('');
  categories = jasmine.createSpy('categories').and.returnValue([]);
  visibleItems = jasmine.createSpy('visibleItems').and.returnValue([]);
  items = jasmine.createSpy('items').and.returnValue([]);
  status = jasmine.createSpy('status').and.returnValue('ready');
  activeTab = jasmine.createSpy('activeTab').and.returnValue('all');
  nextCursor = jasmine.createSpy('nextCursor').and.returnValue(null);
  loadingMore = jasmine.createSpy('loadingMore').and.returnValue(false);
  moreError = jasmine.createSpy('moreError').and.returnValue(false);
  newCount = jasmine.createSpy('newCount').and.returnValue(0);
  toast = jasmine.createSpy('toast').and.returnValue(null);
  isSavedTab = jasmine.createSpy('isSavedTab').and.returnValue(false);
  hasMore = jasmine.createSpy('hasMore').and.returnValue(false);
  init = jasmine.createSpy('init').and.returnValue(Promise.resolve());
  dispose = jasmine.createSpy('dispose');
  onSearchInput = jasmine.createSpy('onSearchInput');
  setTab = jasmine.createSpy('setTab');
  loadMore = jasmine.createSpy('loadMore');
  reload = jasmine.createSpy('reload');
  clearSearch = jasmine.createSpy('clearSearch');
  loadNewPosts = jasmine.createSpy('loadNewPosts');
  setLang = jasmine.createSpy('setLang');
}

const feedItem: any = {
  id: 'n1',
  sourceName: 'Reuters',
  sourceHandle: 'reuters',
  sourceAvatarUrl: 'https://example.invalid/avatar.png',
  title: 'Headline',
  titleEn: 'Headline',
  summary: 'A concise summary shown beneath the headline.',
  url: 'https://example.com/1',
  imageUrl: null,
  publishedAtUtc: '2026-12-17T10:00:00.000Z',
  category: 'markets',
  tickers: [],
  saved: false,
};

describe('NewsPageComponent', () => {
  let fixture: ComponentFixture<NewsPageComponent>;
  let component: NewsPageComponent;
  let facade: FakeFacade;
  let bus: EventBus;
  let router: jasmine.SpyObj<Router>;

  beforeEach(async () => {
    facade = new FakeFacade();
    (facade.items as any).and.returnValue([feedItem]);
    (facade.visibleItems as any).and.returnValue([feedItem]);
    router = jasmine.createSpyObj<Router>('Router', ['navigateByUrl']);
    await TestBed.configureTestingModule({
      imports: [NewsPageComponent],
      providers: [
        I18nService,
        EventBus,
        { provide: ModuleRegistry, useValue: { routeFor: (id: string) => id === 'trading-ai' ? '/trading-ai' : null } },
        { provide: Router, useValue: router },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    })
      .overrideComponent(NewsPageComponent, {
        remove: { providers: [NewsFacade] },
        add: { providers: [{ provide: NewsFacade, useValue: facade }] },
      })
      .compileComponents();

    TestBed.inject(I18nService).register(newsTranslations);
    fixture = TestBed.createComponent(NewsPageComponent);
    component = fixture.componentInstance;
    (component as any).f = facade;
    bus = TestBed.inject(EventBus);
    fixture.detectChanges();
  });

  it('formats relative time in English', () => {
    spyOn(Date, 'now').and.returnValue(new Date('2026-12-17T12:00:00Z').getTime());
    // component uses new Date() internally; stub Date constructor via base now
    jasmine.clock().install();
    jasmine.clock().mockDate(new Date('2026-12-17T12:00:00Z'));
    const rel = (component as any).relativeTime('2026-12-17T11:30:00Z');
    expect(rel).toContain('30');
    expect(rel.toLowerCase()).toMatch(/minute/);
    jasmine.clock().uninstall();
  });

  it('formats relative time in Spanish when lang=es', () => {
    (facade.lang as any).and.returnValue('es');
    jasmine.clock().install();
    jasmine.clock().mockDate(new Date('2026-12-17T12:00:00Z'));
    const rel = (component as any).relativeTime('2026-12-17T10:00:00Z');
    expect(rel).toContain('2');
    expect(rel.toLowerCase()).toMatch(/hora/);
    jasmine.clock().uninstall();
  });

  it('hides media box on image error', () => {
    const box = document.createElement('div');
    box.className = 'news-card__media';
    const img = document.createElement('img');
    box.appendChild(img);
    document.body.appendChild(box);

    (component as any).onImgError({ target: img } as unknown as Event);
    expect(box.style.display).toBe('none');
    box.remove();
  });

  it('renders a clamped summary and opens the original in a safe new tab', () => {
    const summary: HTMLElement = fixture.nativeElement.querySelector('.news-card__summary');
    expect(summary.textContent?.trim()).toBe('A concise summary shown beneath the headline.');
    expect(getComputedStyle(summary).webkitLineClamp).toBe('2');

    const link: HTMLAnchorElement = fixture.nativeElement.querySelector('.news-action[href]');
    expect(link.textContent?.trim()).toBe('View original');
    expect(link.target).toBe('_blank');
    expect(link.rel).toBe('noopener noreferrer');
  });

  it('renders only the source initial in the avatar and ignores avatar URLs', () => {
    const avatar: HTMLElement = fixture.nativeElement.querySelector('.news-card__avatar');
    expect(avatar.textContent?.trim()).toBe('R');
    expect(avatar.querySelector('img')).toBeNull();
    expect(fixture.nativeElement.querySelector('.news-card__avatar-img')).toBeNull();
  });

  it('uses theme tokens for cards, active tabs, and avatars in both themes', () => {
    const hexToRgb = (hex: string): string => {
      const value = hex.replace('#', '');
      return `rgb(${parseInt(value.slice(0, 2), 16)}, ${parseInt(value.slice(2, 4), 16)}, ${parseInt(value.slice(4, 6), 16)})`;
    };
    const token = (name: string): string => {
      const value = getComputedStyle(document.documentElement).getPropertyValue(name).trim();
      return value.startsWith('#') ? hexToRgb(value) : value;
    };
    const originalTheme = document.documentElement.getAttribute('data-theme');

    try {
      for (const theme of ['tokyo-night', 'tokyo-night-light']) {
        document.documentElement.setAttribute('data-theme', theme);

        const card: HTMLElement = fixture.nativeElement.querySelector('.news-card');
        const activeTab: HTMLElement = fixture.nativeElement.querySelector('.news-tab.is-active');
        const avatar: HTMLElement = fixture.nativeElement.querySelector('.news-card__avatar');
        const cardStyle = getComputedStyle(card);
        const tabStyle = getComputedStyle(activeTab);
        const avatarStyle = getComputedStyle(avatar);

        expect(cardStyle.backgroundColor).toBe(token('--bg-surface'));
        expect(cardStyle.borderTopColor).toBe(token('--border-subtle'));
        expect(tabStyle.backgroundColor).toBe(token('--bg-elevated'));
        expect(tabStyle.color).toBe(token('--text-primary'));
        expect(tabStyle.borderTopColor).toBe(token('--accent'));
        expect(avatarStyle.backgroundColor).toBe(token('--bg-elevated'));
        expect(avatarStyle.color).toBe(token('--text-primary'));
      }
    } finally {
      if (originalTheme) document.documentElement.setAttribute('data-theme', originalTheme);
      else document.documentElement.removeAttribute('data-theme');
    }
  });

  it('publishes analyse event and navigates to trading-ai', () => {
    (facade.visibleItems as any).and.returnValue([
      { id: '1', title: 'T', sourceName: 'R', url: 'https://x.com', category: 'forex', tickers: ['EURUSD'] },
    ]);
    const events: any[] = [];
    bus.on<any>('news.analyseRequested').subscribe(e => events.push(e));

    (component as any).analyse();

    expect(events.length).toBe(1);
    expect(events[0].items[0].id).toBe('1');
    expect(router.navigateByUrl).toHaveBeenCalledWith('/trading-ai');
  });
});
