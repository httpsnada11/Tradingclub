import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { dashboardTranslations } from '../../i18n/dashboard.translations';
import { FeedItem } from '../../types/dashboard.types';
import { WhatsNewPanelComponent } from './whats-new-panel.component';

describe('WhatsNewPanelComponent', () => {
  let fixture: ComponentFixture<WhatsNewPanelComponent>;

  const baseItems: FeedItem[] = [
    { id: 'c1', type: 'calendar', title: 'US CPI', subtitle: 'High impact', occurredAt: '2026-12-19T10:00:00Z' },
    { id: 'n1', type: 'notification', title: 'Notice', subtitle: 'Hello', occurredAt: '2026-12-19T09:00:00Z' },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [WhatsNewPanelComponent],
      providers: [provideRouter([])],
    }).compileComponents();

    TestBed.inject(I18nService).register(dashboardTranslations);
    fixture = TestBed.createComponent(WhatsNewPanelComponent);
  });

  function render(items: FeedItem[], extras: Partial<{hasMore: boolean; loadingMore: boolean; moreError: boolean; status: any}> = {}) {
    fixture.componentRef.setInput('items', items);
    fixture.componentRef.setInput('status', extras.status ?? 'ready');
    fixture.componentRef.setInput('hasMore', extras.hasMore ?? false);
    fixture.componentRef.setInput('loadingMore', extras.loadingMore ?? false);
    fixture.componentRef.setInput('moreError', extras.moreError ?? false);
    fixture.detectChanges();
  }

  it('renders a news row with summary as a safe external anchor', () => {
    render([...baseItems, {
      id: 'news-1', type: 'news', title: 'Oil spikes', subtitle: 'Supply shock', occurredAt: '2026-12-19T08:00:00Z', url: 'https://example.com/a'
    }]);

    const link: HTMLAnchorElement | null = fixture.nativeElement.querySelector('a.feed-item__link--news');
    expect(link).not.toBeNull();
    expect(link!.getAttribute('href')).toBe('https://example.com/a');
    expect(link!.getAttribute('target')).toBe('_blank');
    expect(link!.getAttribute('rel')).toBe('noopener noreferrer');
    expect(link!.getAttribute('aria-label')).toContain('Oil spikes');
    expect(link!.getAttribute('aria-label')).toContain('Opens in a new tab');
    expect(fixture.nativeElement.textContent).toContain('News');
    expect(fixture.nativeElement.textContent).toContain('Open');
    expect(fixture.nativeElement.querySelectorAll('.feed-subtitle--clamp').length).toBe(1);
  });

  it('omits summary cleanly when missing', () => {
    render([{ id: 'news-2', type: 'news', title: 'No summary', subtitle: '', occurredAt: '2026-12-19T08:00:00Z', url: 'https://example.com/b' }]);

    const link = fixture.nativeElement.querySelector('a.feed-item__link--news');
    expect(link).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.feed-subtitle--clamp')).toBeNull();
  });

  it('renders a news row without a valid URL as non-clickable text with no Open link', () => {
    render([{ id: 'news-3', type: 'news', title: 'Bad URL', subtitle: 'No link', occurredAt: '2026-12-19T08:00:00Z', url: null }]);

    expect(fixture.nativeElement.querySelector('a.feed-item__link--news')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Bad URL');
    expect(fixture.nativeElement.textContent).not.toContain('Open');
  });

  it('rejects unsafe javascript URLs', () => {
    render([{ id: 'news-4', type: 'news', title: 'XSS', subtitle: 'bad', occurredAt: '2026-12-19T08:00:00Z', url: 'javascript:alert(1)' }]);

    expect(fixture.nativeElement.querySelector('a.feed-item__link--news')).toBeNull();
    expect(fixture.nativeElement.textContent).not.toContain('Open');
  });

  it('keeps existing items when news rows are appended and shows load more', () => {
    render([...baseItems, { id: 'news-5', type: 'news', title: 'Late', subtitle: 's', occurredAt: '2026-12-19T07:00:00Z', url: 'https://example.com/c' }], { hasMore: true });

    const items = fixture.nativeElement.querySelectorAll('.feed-item');
    expect(items.length).toBe(3);
    expect(items[0].textContent).toContain('US CPI');
    expect(items[2].textContent).toContain('Late');
    const btn: HTMLButtonElement = fixture.nativeElement.querySelector('.feed-more');
    expect(btn).not.toBeNull();
    btn.click();
  });
});
