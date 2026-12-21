import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { EventBus } from '../../../shared/events/event-bus';
import { newsTranslations } from '../i18n/news.translations';
import { ModuleRegistry } from '../../registry/module-registry';
import { NewsFacade } from '../hooks/news.facade';
import { ShareService } from '../services/share.service';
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
  toggleSave = jasmine.createSpy('toggleSave');
  showToast = jasmine.createSpy('showToast');
}

const feedItem: any = {
  id: 'n1',
  sourceName: 'Reuters',
  sourceHandle: 'reuters',
  sourceAvatarUrl: 'https://example.invalid/avatar.png',
  title: 'Headline A&B? # "quote" \uD83D\uDE00',
  titleEn: 'Headline A&B? # "quote" \uD83D\uDE00',
  summary: 'A concise summary shown beneath the headline.',
  url: 'https://example.com/1?utm_source=x&id=2#frag',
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
  const originalShare = (navigator as any).share;
  const originalCanShare = (navigator as any).canShare;
  const originalClipboard = (navigator as any).clipboard;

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
        ShareService,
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

  afterEach(() => {
    (navigator as any).share = originalShare;
    (navigator as any).canShare = originalCanShare;
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: originalClipboard });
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

  it('shows outline bookmark when unsaved and filled bookmark when saved without changing button styling', () => {
    (facade.visibleItems as jasmine.Spy).and.returnValue([{ ...feedItem, saved: false }]);
    (facade.items as jasmine.Spy).and.returnValue([{ ...feedItem, saved: false }]);
    const unsavedFixture = TestBed.createComponent(NewsPageComponent);
    (unsavedFixture.componentInstance as any).f = facade;
    unsavedFixture.detectChanges();

    const unsavedBtn: HTMLButtonElement = unsavedFixture.nativeElement.querySelector('.news-action--save');
    const unsavedIcon = unsavedBtn.querySelector('.news-action__icon--bookmark') as SVGElement;
    const unsavedStyle = getComputedStyle(unsavedBtn);
    const unsavedBg = unsavedStyle.backgroundColor;
    const unsavedBorder = unsavedStyle.borderTopColor;
    const unsavedColor = unsavedStyle.color;

    expect(unsavedBtn.getAttribute('aria-pressed')).toBe('false');
    expect(unsavedBtn.getAttribute('aria-label')).toBe('Save');
    expect(unsavedBtn.textContent?.trim()).toBe('Save');
    expect(unsavedIcon.getAttribute('fill')).toBe('none');
    expect(unsavedIcon.classList.contains('is-saved')).toBe(false);

    (facade.visibleItems as jasmine.Spy).and.returnValue([{ ...feedItem, saved: true }]);
    (facade.items as jasmine.Spy).and.returnValue([{ ...feedItem, saved: true }]);
    const savedFixture = TestBed.createComponent(NewsPageComponent);
    (savedFixture.componentInstance as any).f = facade;
    savedFixture.detectChanges();

    const savedBtn: HTMLButtonElement = savedFixture.nativeElement.querySelector('.news-action--save');
    const savedIcon = savedBtn.querySelector('.news-action__icon--bookmark') as SVGElement;
    const savedStyle = getComputedStyle(savedBtn);

    expect(savedBtn.getAttribute('aria-pressed')).toBe('true');
    expect(savedBtn.getAttribute('aria-label')).toBe('Saved');
    expect(savedBtn.textContent?.trim()).toBe('Saved');
    expect(savedIcon.getAttribute('fill')).toBe('currentColor');
    expect(savedIcon.classList.contains('is-saved')).toBe(true);

    expect(savedBtn.className).toBe(unsavedBtn.className);
    expect(savedStyle.backgroundColor).toBe(unsavedBg);
    expect(savedStyle.borderTopColor).toBe(unsavedBorder);
    expect(savedStyle.color).toBe(unsavedColor);
  });

  it('keeps share and view-original actions as the same action button type without pressed-state styling hooks', () => {
    const link: HTMLAnchorElement = fixture.nativeElement.querySelector('a.news-action');
    const shareBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--share');
    const saveBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--save');

    expect(link.className).toBe('news-action');
    expect(shareBtn.className).toContain('news-action');
    expect(saveBtn.className).toContain('news-action');
    expect(shareBtn.getAttribute('aria-pressed')).toBeNull();
    expect(link.getAttribute('aria-pressed')).toBeNull();
  });

  it('calls native share with cleaned title/url and no text', async () => {
    const share = jasmine.createSpy('share').and.resolveTo(undefined);
    const canShare = jasmine.createSpy('canShare').and.returnValue(true);
    (navigator as any).share = share;
    (navigator as any).canShare = canShare;

    const shareBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--share');
    shareBtn.click();
    await fixture.whenStable();

    expect(share).toHaveBeenCalledWith({ title: feedItem.title, url: 'https://example.com/1?id=2' });
    expect(share.calls.mostRecent().args[0].text).toBeUndefined();
    expect(fixture.nativeElement.querySelector('.share-menu__panel')).toBeNull();
  });

  it('opens fallback when canShare is false and closes on outside click', async () => {
    (navigator as any).share = jasmine.createSpy('share');
    (navigator as any).canShare = jasmine.createSpy('canShare').and.returnValue(false);
    const shareBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--share');

    shareBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(shareBtn.getAttribute('aria-expanded')).toBe('true');
    const panel: HTMLElement = fixture.nativeElement.querySelector('.share-menu__panel');
    expect(panel.getAttribute('role')).toBe('menu');
    const items = fixture.nativeElement.querySelectorAll('[role="menuitem"]');
    expect(items.length).toBe(7);

    document.body.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.share-menu__panel')).toBeNull();
  });

  it('is silent on AbortError and opens fallback on other share errors', async () => {
    const share = jasmine.createSpy('share').and.rejectWith(new DOMException('cancel', 'AbortError'));
    (navigator as any).share = share;
    (navigator as any).canShare = jasmine.createSpy('canShare').and.returnValue(true);
    const shareBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--share');

    shareBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.share-menu__panel')).toBeNull();
    expect(facade.showToast).not.toHaveBeenCalled();

    share.and.rejectWith(new Error('boom'));
    shareBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.share-menu__panel')).not.toBeNull();
  });

  it('copies link from fallback and shows toast', async () => {
    (navigator as any).share = undefined;
    const writeText = jasmine.createSpy('writeText').and.resolveTo(undefined);
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } });
    const shareBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--share');

    shareBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const copyBtn: HTMLButtonElement = fixture.nativeElement.querySelector('[data-share-menu-item]');
    copyBtn.click();
    await fixture.whenStable();

    expect(writeText).toHaveBeenCalledWith('https://example.com/1?id=2');
    expect(facade.showToast).toHaveBeenCalledWith('Link copied');
  });

  it('shows error toast when copy fails', async () => {
    (navigator as any).share = undefined;
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText: jasmine.createSpy().and.rejectWith(new Error('no')) } });
    spyOn(document, 'execCommand').and.returnValue(false);
    const shareBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--share');

    shareBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const copyBtn: HTMLButtonElement = fixture.nativeElement.querySelector('[data-share-menu-item]');
    copyBtn.click();
    await fixture.whenStable();

    expect(facade.showToast).toHaveBeenCalledWith('Could not copy link');
  });

  it('disables share button for invalid URL', () => {
    (facade.visibleItems as jasmine.Spy).and.returnValue([{ ...feedItem, url: 'javascript:alert(1)' }]);
    (facade.items as jasmine.Spy).and.returnValue([{ ...feedItem, url: 'javascript:alert(1)' }]);
    const localFixture = TestBed.createComponent(NewsPageComponent);
    (localFixture.componentInstance as any).f = facade;
    localFixture.detectChanges();

    const shareBtn: HTMLButtonElement = localFixture.nativeElement.querySelector('.news-action--share');
    expect(shareBtn.disabled).toBe(true);
  });

  it('supports keyboard navigation and focus return in fallback menu', async () => {
    (navigator as any).share = undefined;
    const shareBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--share');
    shareBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    const items = Array.from(fixture.nativeElement.querySelectorAll('[data-share-menu-item]')) as HTMLButtonElement[];
    items[0].focus();
    expect(document.activeElement).toBe(items[0]);

    items[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
    fixture.detectChanges();
    expect(document.activeElement).toBe(items[1]);

    items[1].dispatchEvent(new KeyboardEvent('keydown', { key: 'End', bubbles: true }));
    fixture.detectChanges();
    expect(document.activeElement).toBe(items[items.length - 1]);

    items[items.length - 1].dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.share-menu__panel')).toBeNull();
  });

  it('opens fallback target URLs with noopener and noreferrer', async () => {
    (navigator as any).share = undefined;
    const openSpy = spyOn(window, 'open');
    const shareBtn: HTMLButtonElement = fixture.nativeElement.querySelector('.news-action--share');
    shareBtn.click();
    await fixture.whenStable();
    fixture.detectChanges();

    const menuItems = Array.from(fixture.nativeElement.querySelectorAll('[data-share-menu-item]')) as HTMLButtonElement[];
    menuItems[1].click();

    expect(openSpy).toHaveBeenCalled();
    const args = openSpy.calls.mostRecent().args;
    expect(args[1]).toBe('_blank');
    expect(args[2]).toBe('noopener,noreferrer');
    expect(String(args[0])).toContain('https://wa.me/?text=');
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
