import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { JournalApiClient } from '../../api/journal-api.client';
import { JournalFacade } from '../../journal.facade';
import { ManualTradeDto } from '../../types/journal.types';
import { TradesPanelComponent, createEmptyTradeForm, validateTradeForm } from './trades-panel.component';

describe('TradesPanelComponent', () => {
  let api: jasmine.SpyObj<JournalApiClient>;
  let facade: JournalFacade;

  beforeEach(async () => {
    api = jasmine.createSpyObj<JournalApiClient>('JournalApiClient', [
      'listTrades',
      'createTrade',
      'updateTrade',
      'deleteTrade',
    ]);
    api.listTrades.and.returnValue(of([]));

    await TestBed.configureTestingModule({
      imports: [TradesPanelComponent],
      providers: [
        JournalFacade,
        { provide: JournalApiClient, useValue: api },
      ],
    }).compileComponents();

    facade = TestBed.inject(JournalFacade);
  });

  it('validates trade form fields', () => {
    const form = createEmptyTradeForm();
    form.symbol = '   ';
    form.volume = '0';
    form.openedAtLocal = '2026-12-28T10:00';
    form.closedAtLocal = '2026-12-28T09:00';
    form.currency = 'TOOLONGCUR';

    const errors = validateTradeForm(form);
    expect(errors['symbol']).toBeTruthy();
    expect(errors['volume']).toBeTruthy();
    expect(errors['closedAtUtc']).toBeTruthy();
    expect(errors['currency']).toBeTruthy();
  });

  it('applies filters and pagination via facade', () => {
    const fixture = TestBed.createComponent(TradesPanelComponent);
    const comp = fixture.componentInstance;

    comp.filterSymbol.set('XAUUSD');
    comp.filterDirection.set('buy');
    comp.filterSource.set('manual');
    comp.applyFilters();

    expect(api.listTrades).toHaveBeenCalledWith({
      symbol: 'XAUUSD',
      direction: 'buy',
      source: 'manual',
      limit: 20,
      offset: 0,
    });

    comp.nextPage();
    expect(api.listTrades).toHaveBeenCalledWith({
      symbol: 'XAUUSD',
      direction: 'buy',
      source: 'manual',
      limit: 20,
      offset: 20,
    });
  });

  it('keeps form open and retains values when create fails', async () => {
    api.createTrade.and.returnValue(throwError(() => new HttpErrorResponse({ status: 400, error: { title: 'Bad request' } })));
    const fixture = TestBed.createComponent(TradesPanelComponent);
    const comp = fixture.componentInstance;

    comp.openCreateForm();
    comp.patchForm('symbol', 'GBPUSD');
    comp.patchForm('volume', '2');
    await comp.submitForm();

    expect(comp.formOpen()).toBe(true);
    expect(comp.form().symbol).toBe('GBPUSD');
    expect(comp.form().volume).toBe('2');
    expect(facade.error()).toBe('Bad request');
  });

  it('marks synced trades as read-only and blocks editing', () => {
    const synced: ManualTradeDto = {
      id: 's1',
      platform: 'mt5',
      source: 'bridge_sync',
      symbol: 'EURUSD',
      direction: 'sell',
      volume: 1,
      openPrice: 1.1,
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
    facade.trades.set([synced]);

    const fixture = TestBed.createComponent(TradesPanelComponent);
    fixture.detectChanges();
    const comp = fixture.componentInstance;

    expect((fixture.nativeElement as HTMLElement).querySelector('.badge-readonly')).not.toBeNull();
    comp.openEditForm(synced);
    expect(comp.formOpen()).toBe(false);
  });
});
