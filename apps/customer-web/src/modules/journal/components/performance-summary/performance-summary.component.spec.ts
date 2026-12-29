import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { JournalApiClient } from '../../api/journal-api.client';
import { JournalFacade } from '../../journal.facade';
import { JournalPerformanceSummaryDto } from '../../types/journal.types';
import {
  PerformanceSummaryComponent,
  validateCustomDateRange,
} from './performance-summary.component';

describe('PerformanceSummaryComponent', () => {
  let api: jasmine.SpyObj<JournalApiClient>;
  let facade: JournalFacade;

  beforeEach(async () => {
    api = jasmine.createSpyObj<JournalApiClient>('JournalApiClient', [
      'getPerformanceSummary',
      'getSymbolPerformance',
    ]);
    api.getPerformanceSummary.and.returnValue(of({
      fromUtc: null,
      toUtc: null,
      closedCount: 0,
      scoredTrades: 0,
      unscoredTrades: 0,
      openTrades: 0,
      byCurrency: [],
    }));
    api.getSymbolPerformance.and.returnValue(of([]));

    await TestBed.configureTestingModule({
      imports: [PerformanceSummaryComponent],
      providers: [
        JournalFacade,
        { provide: JournalApiClient, useValue: api },
      ],
    }).compileComponents();

    facade = TestBed.inject(JournalFacade);
  });

  it('validates custom date ranges properly', () => {
    const nowMs = Date.parse('2026-12-28T12:00:00Z');
    expect(validateCustomDateRange('', '2026-12-20', nowMs)).toContain('required');
    expect(validateCustomDateRange('2026-12-20', '2026-12-10', nowMs)).toContain('on or before');
    expect(validateCustomDateRange('2026-12-20', '2026-12-29', nowMs)).toContain('future');
    expect(validateCustomDateRange('2025-12-01', '2026-12-20', nowMs)).toContain('366 days');
    expect(validateCustomDateRange('2026-12-01', '2026-12-20', nowMs)).toBeNull();
  });

  it('switches periods and defers API call on custom until applied', () => {
    const fixture = TestBed.createComponent(PerformanceSummaryComponent);
    const comp = fixture.componentInstance;

    comp.selectPeriod('60d');
    expect(api.getPerformanceSummary).toHaveBeenCalledWith({ period: '60d' });

    api.getPerformanceSummary.calls.reset();
    comp.selectPeriod('custom');
    expect(facade.selectedPeriod()).toBe('custom');
    expect(api.getPerformanceSummary).not.toHaveBeenCalled();

    comp.fromDate.set('2026-12-20');
    comp.toDate.set('2026-12-10');
    comp.applyCustomRange();
    expect(comp.rangeError()).toContain('on or before');
    expect(api.getPerformanceSummary).not.toHaveBeenCalled();
  });

  it('renders separate currency groups without combining them', () => {
    const summary: JournalPerformanceSummaryDto = {
      fromUtc: null,
      toUtc: null,
      closedCount: 3,
      scoredTrades: 3,
      unscoredTrades: 0,
      openTrades: 1,
      byCurrency: [
        {
          currency: 'USD',
          closedCount: 2,
          scoredTrades: 2,
          unscoredTrades: 0,
          winningTrades: 2,
          losingTrades: 0,
          breakevenTrades: 0,
          winRate: 100,
          totalWinPnl: 250,
          totalLossPnl: 0,
          totalNetPnl: 250,
          averageWin: 125,
          averageLoss: null,
          profitFactor: null,
        },
        {
          currency: 'UNSPECIFIED',
          closedCount: 1,
          scoredTrades: 1,
          unscoredTrades: 0,
          winningTrades: 1,
          losingTrades: 0,
          breakevenTrades: 0,
          winRate: 100,
          totalWinPnl: 50,
          totalLossPnl: 0,
          totalNetPnl: 50,
          averageWin: 50,
          averageLoss: null,
          profitFactor: null,
        },
      ],
    };

    facade.performance.set(summary);
    const fixture = TestBed.createComponent(PerformanceSummaryComponent);
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('USD');
    expect(text).toContain('UNSPECIFIED');
    expect(text).toContain('250.00 USD');
    expect(text).toContain('50.00 UNSPECIFIED');
  });
});
