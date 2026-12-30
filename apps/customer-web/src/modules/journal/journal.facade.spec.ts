import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { JournalApiClient } from './api/journal-api.client';
import { JournalFacade, parseJournalError } from './journal.facade';
import {
  JournalEntryDto,
  JournalPerformanceSummaryDto,
  JournalTagDto,
  ManualTradeDto,
  SymbolPerformanceDto,
} from './types/journal.types';

describe('JournalFacade', () => {
  let api: jasmine.SpyObj<JournalApiClient>;
  let facade: JournalFacade;

  beforeEach(() => {
    api = jasmine.createSpyObj<JournalApiClient>('JournalApiClient', [
      'getPerformanceSummary',
      'getSymbolPerformance',
      'listEntries',
      'listTrades',
      'listTags',
    ]);

    TestBed.configureTestingModule({
      providers: [
        JournalFacade,
        { provide: JournalApiClient, useValue: api },
      ],
    });

    facade = TestBed.inject(JournalFacade);
  });

  it('starts on overview tab and clears errors when switching tabs', () => {
    expect(facade.activeTab()).toBe('overview');
    facade.error.set('Some error');
    facade.fieldErrors.set({ title: ['Required'] });

    facade.setTab('trades');

    expect(facade.activeTab()).toBe('trades');
    expect(facade.error()).toBeNull();
    expect(facade.fieldErrors()).toEqual({});
  });

  it('loads overview summary and symbol performance', async () => {
    const summary: JournalPerformanceSummaryDto = {
      fromUtc: null,
      toUtc: null,
      closedCount: 2,
      scoredTrades: 2,
      unscoredTrades: 0,
      openTrades: 1,
      byCurrency: [],
    };
    const symbols: SymbolPerformanceDto[] = [];
    api.getPerformanceSummary.and.returnValue(of(summary));
    api.getSymbolPerformance.and.returnValue(of(symbols));

    await facade.loadOverview('60d');

    expect(facade.selectedPeriod()).toBe('60d');
    expect(facade.performance()).toEqual(summary);
    expect(facade.symbolPerformance()).toEqual(symbols);
    expect(facade.loading()).toBe(false);
    expect(facade.error()).toBeNull();
  });

  it('loads entries, trades, and tags', async () => {
    const entry: JournalEntryDto = {
      id: 'e1',
      entryKind: 'trade',
      title: 'Breakout',
      reviewPeriod: null,
      periodStartUtc: null,
      periodEndUtc: null,
      rating: 4,
      summary: null,
      createdAtUtc: '2026-12-28T10:00:00Z',
      updatedAtUtc: '2026-12-28T10:00:00Z',
    };
    const trade: ManualTradeDto = {
      id: 't1',
      platform: 'manual',
      source: 'manual',
      symbol: 'XAUUSD',
      direction: 'buy',
      volume: 1,
      openPrice: 2000,
      closePrice: null,
      openedAtUtc: '2026-12-28T09:00:00Z',
      closedAtUtc: null,
      realizedPnl: null,
      commission: null,
      swap: null,
      netPnl: null,
      currency: 'USD',
      createdAtUtc: '2026-12-28T09:00:00Z',
      updatedAtUtc: '2026-12-28T09:00:00Z',
    };
    const tag: JournalTagDto = {
      id: 'g1',
      name: 'A+',
      kind: 'setup',
      color: '#10B981',
      createdAtUtc: '2026-12-28T08:00:00Z',
    };

    api.listEntries.and.returnValue(of([entry]));
    api.listTrades.and.returnValue(of([trade]));
    api.listTags.and.returnValue(of([tag]));

    await facade.loadEntries();
    await facade.loadTrades();
    await facade.loadTags();

    expect(facade.entries()).toEqual([entry]);
    expect(facade.trades()).toEqual([trade]);
    expect(facade.tags()).toEqual([tag]);
  });

  it('captures validation errors from HttpErrorResponse', async () => {
    const httpErr = new HttpErrorResponse({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: { entryKind: ['Too many linked trades.'] },
      },
    });
    api.listEntries.and.returnValue(throwError(() => httpErr));

    await facade.loadEntries();

    expect(facade.loading()).toBe(false);
    expect(facade.error()).toBe('One or more validation errors occurred.');
    expect(facade.fieldErrors()).toEqual({ entryKind: ['Too many linked trades.'] });
  });

  it('parses network and conflict errors cleanly', () => {
    const network = parseJournalError(new HttpErrorResponse({ status: 0 }));
    expect(network.message).toContain('Unable to reach the server');

    const conflict = parseJournalError(
      new HttpErrorResponse({ status: 409, error: { detail: 'Already exists.' } }),
    );
    expect(conflict.message).toBe('Already exists.');
  });
});
