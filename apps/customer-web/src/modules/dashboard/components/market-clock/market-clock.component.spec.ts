import { ComponentFixture, TestBed } from '@angular/core/testing';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { dashboardTranslations } from '../../i18n/dashboard.translations';
import { MarketClockComponent } from './market-clock.component';

describe('MarketClockComponent', () => {
  let fixture: ComponentFixture<MarketClockComponent>;

  async function setup(isoNow: string): Promise<void> {
    jasmine.clock().install();
    jasmine.clock().mockDate(new Date(isoNow));

    await TestBed.configureTestingModule({
      imports: [MarketClockComponent],
    }).compileComponents();

    TestBed.inject(I18nService).register(dashboardTranslations);
    fixture = TestBed.createComponent(MarketClockComponent);
    fixture.detectChanges();
  }

  afterEach(() => {
    fixture?.destroy();
    jasmine.clock().uninstall();
  });

  it('renders four named cells, one open ring, one Next badge and no live region', async () => {
    await setup('2026-01-05T12:00:00Z');

    const cells = fixture.nativeElement.querySelectorAll('.market-clock__cell');
    const openCells = fixture.nativeElement.querySelectorAll('.market-clock__cell--open');
    const next = fixture.nativeElement.querySelector('.market-clock__next');

    expect(cells.length).toBe(4);
    expect(openCells.length).toBe(1);
    expect(openCells[0].getAttribute('aria-label')).toContain('London, 12:00, open');
    expect(openCells[0].getAttribute('aria-label')).toContain(
      'closes in 5 hours 0 minutes',
    );
    expect(next.closest('li').getAttribute('aria-label')).toContain('New York');
    expect(fixture.nativeElement.querySelector('[aria-live]')).toBeNull();
  });

  it('updates the displayed time every 30 seconds', async () => {
    await setup('2026-01-05T12:00:50Z');

    const time = (): string =>
      fixture.nativeElement.querySelectorAll('.market-clock__time')[2].textContent.trim();

    expect(time()).toBe('12:00');
    jasmine.clock().tick(30_000);
    fixture.detectChanges();
    expect(time()).toBe('12:01');
  });

  it('pauses while hidden and refreshes immediately when visible again', async () => {
    await setup('2026-01-05T12:00:50Z');
    const hidden = spyOnProperty(document, 'hidden', 'get').and.returnValue(true);
    const time = (): string =>
      fixture.nativeElement.querySelectorAll('.market-clock__time')[2].textContent.trim();

    document.dispatchEvent(new Event('visibilitychange'));
    jasmine.clock().tick(60_000);
    fixture.detectChanges();
    expect(time()).toBe('12:00');

    hidden.and.returnValue(false);
    document.dispatchEvent(new Event('visibilitychange'));
    fixture.detectChanges();
    expect(time()).toBe('12:01');

    jasmine.clock().tick(30_000);
    fixture.detectChanges();
    expect(time()).toBe('12:02');
  });
});
