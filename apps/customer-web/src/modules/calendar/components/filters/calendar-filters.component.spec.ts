import { ComponentFixture, TestBed } from '@angular/core/testing';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { CalendarContentService } from '../../i18n/calendar-content.service';
import { CalendarFiltersComponent } from './calendar-filters.component';

describe('CalendarFiltersComponent', () => {
  let fixture: ComponentFixture<CalendarFiltersComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [CalendarFiltersComponent],
      providers: [I18nService, CalendarContentService],
    }).compileComponents();

    fixture = TestBed.createComponent(CalendarFiltersComponent);
    fixture.componentRef.setInput('impact', 'all');
    fixture.componentRef.setInput('currency', 'all');
    fixture.componentRef.setInput('currencies', [
      'AUD',
      'BRL',
      'CAD',
      'CHF',
      'CNY',
      'EUR',
      'GBP',
      'JPY',
      'USD',
      'GLOBAL',
    ]);
    fixture.nativeElement.style.width = '393px';
    fixture.detectChanges();
  });

  it('keeps the currency row within a 393px page and scrollable', () => {
    const filters = fixture.nativeElement.querySelector('.filters') as HTMLElement;
    filters.style.flexDirection = 'column';
    filters.style.alignItems = 'stretch';
    fixture.detectChanges();

    const row = fixture.nativeElement.querySelector('.currency-scroll') as HTMLElement;
    const style = getComputedStyle(row);

    expect(style.overflowX).toBe('auto');
    expect(style.minWidth).toBe('0px');
    expect(row.clientWidth).toBeLessThanOrEqual(393);
    expect(row.scrollWidth).toBeGreaterThan(row.clientWidth);
  });

  it('keeps every chip at its natural width', () => {
    const chips = Array.from(
      fixture.nativeElement.querySelectorAll('.currency-scroll .chip'),
    ) as HTMLElement[];

    expect(chips.length).toBeGreaterThan(1);
    for (const chip of chips) {
      expect(getComputedStyle(chip).flexShrink).toBe('0');
    }
  });
});
