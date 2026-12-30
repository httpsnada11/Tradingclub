import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { JournalFacade } from '../../journal.facade';
import {
  ManualTradeDto,
  TradeDirection,
  TradeListQuery,
  UpsertManualTradeRequest,
} from '../../types/journal.types';

export interface TradeFormModel {
  symbol: string;
  direction: TradeDirection;
  volume: string;
  openPrice: string;
  closePrice: string;
  openedAtLocal: string;
  closedAtLocal: string;
  realizedPnl: string;
  commission: string;
  swap: string;
  currency: string;
}

export function createEmptyTradeForm(): TradeFormModel {
  return {
    symbol: '',
    direction: 'buy',
    volume: '1',
    openPrice: '',
    closePrice: '',
    openedAtLocal: new Date().toISOString().slice(0, 16),
    closedAtLocal: '',
    realizedPnl: '',
    commission: '',
    swap: '',
    currency: 'USD',
  };
}

export function validateTradeForm(form: TradeFormModel): Record<string, string> {
  const errors: Record<string, string> = {};
  const symbol = form.symbol.trim();
  if (!symbol || symbol.length > 40) {
    errors['symbol'] = 'Symbol is required (max 40 characters).';
  }
  const volume = Number(form.volume);
  if (!form.volume || Number.isNaN(volume) || volume <= 0) {
    errors['volume'] = 'Volume must be greater than 0.';
  }
  if (!form.openedAtLocal) {
    errors['openedAtUtc'] = 'Open time is required.';
  }
  if (form.closedAtLocal && form.openedAtLocal) {
    if (Date.parse(form.closedAtLocal) < Date.parse(form.openedAtLocal)) {
      errors['closedAtUtc'] = 'Close time must be on or after open time.';
    }
  }
  if (form.currency.trim().length > 8) {
    errors['currency'] = 'Currency must be at most 8 characters.';
  }
  return errors;
}

@Component({
  selector: 'app-trades-panel',
  standalone: true,
  imports: [DecimalPipe, FormsModule, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="trades-section">
      <div class="trades-toolbar">
        <form class="filter-bar" (ngSubmit)="applyFilters()" novalidate>
          <label class="field-inline">
            <span>{{ i18n.t('journal.trades.filterSymbol') }}</span>
            <input type="text" name="filterSymbol" [ngModel]="filterSymbol()" (ngModelChange)="filterSymbol.set($event)" placeholder="XAUUSD" />
          </label>
          <label class="field-inline">
            <span>{{ i18n.t('journal.trades.filterDirection') }}</span>
            <select name="filterDirection" [ngModel]="filterDirection()" (ngModelChange)="filterDirection.set($event)">
              <option value="">{{ i18n.t('journal.trades.all') }}</option>
              <option value="buy">Buy</option>
              <option value="sell">Sell</option>
            </select>
          </label>
          <label class="field-inline">
            <span>{{ i18n.t('journal.trades.filterSource') }}</span>
            <select name="filterSource" [ngModel]="filterSource()" (ngModelChange)="filterSource.set($event)">
              <option value="">{{ i18n.t('journal.trades.all') }}</option>
              <option value="manual">Manual</option>
              <option value="bridge_sync">Synced</option>
            </select>
          </label>
          <button type="submit" class="btn-secondary">{{ i18n.t('journal.trades.filter') }}</button>
          <button type="button" class="btn-secondary" (click)="clearFilters()">{{ i18n.t('journal.trades.clear') }}</button>
        </form>

        <button type="button" class="btn-primary" (click)="openCreateForm()">
          {{ i18n.t('journal.trades.newTrade') }}
        </button>
      </div>

      @if (formOpen()) {
        <form class="trade-form" (ngSubmit)="submitForm()" novalidate>
          <h3>{{ editingTradeId() ? i18n.t('journal.trades.editTrade') : i18n.t('journal.trades.createTrade') }}</h3>
          <div class="form-grid">
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.symbol') }} *</span>
              <input type="text" name="symbol" [ngModel]="form().symbol" (ngModelChange)="patchForm('symbol', $event)" />
              @if (clientErrors()['symbol']; as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.direction') }} *</span>
              <select name="direction" [ngModel]="form().direction" (ngModelChange)="patchForm('direction', $event)">
                <option value="buy">Buy</option>
                <option value="sell">Sell</option>
              </select>
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.volume') }} *</span>
              <input type="number" step="any" name="volume" [ngModel]="form().volume" (ngModelChange)="patchForm('volume', $event)" />
              @if (clientErrors()['volume']; as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.currency') }}</span>
              <input type="text" name="currency" maxlength="8" [ngModel]="form().currency" (ngModelChange)="patchForm('currency', $event)" />
              @if (clientErrors()['currency']; as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.openPrice') }}</span>
              <input type="number" step="any" name="openPrice" [ngModel]="form().openPrice" (ngModelChange)="patchForm('openPrice', $event)" />
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.closePrice') }}</span>
              <input type="number" step="any" name="closePrice" [ngModel]="form().closePrice" (ngModelChange)="patchForm('closePrice', $event)" />
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.openedAt') }} *</span>
              <input type="datetime-local" name="openedAt" [ngModel]="form().openedAtLocal" (ngModelChange)="patchForm('openedAtLocal', $event)" />
              @if (clientErrors()['openedAtUtc']; as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.closedAt') }}</span>
              <input type="datetime-local" name="closedAt" [ngModel]="form().closedAtLocal" (ngModelChange)="patchForm('closedAtLocal', $event)" />
              @if (clientErrors()['closedAtUtc']; as err) {
                <span class="field-error" role="alert">{{ err }}</span>
              }
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.realizedPnl') }}</span>
              <input type="number" step="any" name="realizedPnl" [ngModel]="form().realizedPnl" (ngModelChange)="patchForm('realizedPnl', $event)" />
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.commission') }}</span>
              <input type="number" step="any" name="commission" [ngModel]="form().commission" (ngModelChange)="patchForm('commission', $event)" />
            </label>
            <label class="form-field">
              <span>{{ i18n.t('journal.trades.swap') }}</span>
              <input type="number" step="any" name="swap" [ngModel]="form().swap" (ngModelChange)="patchForm('swap', $event)" />
            </label>
          </div>
          <div class="form-actions">
            <button type="submit" class="btn-primary" [disabled]="saving()">
              {{ saving() ? i18n.t('journal.trades.saving') : i18n.t('journal.trades.save') }}
            </button>
            <button type="button" class="btn-secondary" (click)="closeForm()" [disabled]="saving()">
              {{ i18n.t('journal.trades.cancel') }}
            </button>
          </div>
        </form>
      }

      @if (facade.trades().length === 0) {
        <app-state-message
          [title]="i18n.t('journal.trades.emptyTitle')"
          [message]="i18n.t('journal.trades.emptyMessage')"
        />
      } @else {
        <div class="table-wrap">
          <table class="trades-table">
            <thead>
              <tr>
                <th>{{ i18n.t('journal.trades.symbol') }}</th>
                <th>{{ i18n.t('journal.trades.direction') }}</th>
                <th>{{ i18n.t('journal.trades.volume') }}</th>
                <th>{{ i18n.t('journal.trades.netPnl') }}</th>
                <th>{{ i18n.t('journal.trades.source') }}</th>
                <th>{{ i18n.t('journal.trades.actions') }}</th>
              </tr>
            </thead>
            <tbody>
              @for (trade of facade.trades(); track trade.id) {
                <tr>
                  <td><strong>{{ trade.symbol }}</strong></td>
                  <td class="dir-cell">{{ trade.direction.toUpperCase() }}</td>
                  <td>{{ trade.volume | number: '1.2-4' }}</td>
                  <td [class.pos]="(trade.netPnl ?? 0) > 0" [class.neg]="(trade.netPnl ?? 0) < 0">
                    {{ trade.netPnl !== null ? (trade.netPnl | number: '1.2-2') : '—' }}
                    {{ trade.currency ?? '' }}
                  </td>
                  <td>
                    @if (isManual(trade)) {
                      <span class="badge badge-manual">Manual</span>
                    } @else {
                      <span class="badge badge-readonly">{{ i18n.t('journal.trades.readOnly') }}</span>
                    }
                  </td>
                  <td class="actions-cell">
                    @if (isManual(trade)) {
                      <button type="button" class="btn-link" (click)="openEditForm(trade)">{{ i18n.t('journal.trades.edit') }}</button>
                      <button type="button" class="btn-link danger" (click)="confirmDelete.set(trade)">{{ i18n.t('journal.trades.delete') }}</button>
                    } @else {
                      <span class="muted">—</span>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>

        <div class="pager">
          <button type="button" class="btn-secondary" [disabled]="offset() === 0" (click)="prevPage()">
            {{ i18n.t('journal.trades.prev') }}
          </button>
          <span>{{ i18n.t('journal.trades.page') }} {{ pageNumber() }}</span>
          <button type="button" class="btn-secondary" [disabled]="facade.trades().length < pageSize" (click)="nextPage()">
            {{ i18n.t('journal.trades.next') }}
          </button>
        </div>
      }

      @if (confirmDelete(); as target) {
        <div class="modal-backdrop" (click)="confirmDelete.set(null)">
          <div class="modal-card" role="dialog" aria-modal="true" [attr.aria-label]="i18n.t('journal.trades.deleteConfirmTitle')" (click)="$event.stopPropagation()">
            <h3>{{ i18n.t('journal.trades.deleteConfirmTitle') }}</h3>
            <p>{{ i18n.t('journal.trades.deleteConfirmBody') }} <strong>{{ target.symbol }}</strong>?</p>
            <div class="form-actions">
              <button type="button" class="btn-danger" [disabled]="saving()" (click)="executeDelete(target.id)">
                {{ i18n.t('journal.trades.delete') }}
              </button>
              <button type="button" class="btn-secondary" (click)="confirmDelete.set(null)">
                {{ i18n.t('journal.trades.cancel') }}
              </button>
            </div>
          </div>
        </div>
      }
    </section>
  `,
  styles: `
    .trades-section { display: flex; flex-direction: column; gap: 1rem; }
    .trades-toolbar { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-end; gap: 0.75rem; }
    .filter-bar { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 0.5rem; }
    .field-inline, .form-field { display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8125rem; color: var(--text-secondary, inherit); }
    input, select { padding: 0.4rem 0.6rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); border-radius: var(--radius-md, 6px); background: var(--bg-surface, transparent); color: var(--text-primary, inherit); font: inherit; }
    .btn-primary, .btn-secondary, .btn-danger { padding: 0.45rem 0.85rem; border-radius: var(--radius-md, 6px); font: inherit; font-size: 0.875rem; font-weight: 500; cursor: pointer; border: 1px solid transparent; }
    .btn-primary { background: var(--accent, #2563eb); color: #fff; }
    .btn-secondary { background: var(--bg-surface, transparent); color: var(--text-primary, inherit); border-color: var(--border-subtle, rgba(128,128,128,0.35)); }
    .btn-danger { background: var(--danger, #dc2626); color: #fff; }
    .btn-link { background: transparent; border: none; color: var(--accent, #2563eb); cursor: pointer; font: inherit; padding: 0.2rem 0.4rem; }
    .btn-link.danger { color: var(--danger, #dc2626); }
    .trade-form { padding: 1rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.25)); border-radius: var(--radius-md, 8px); display: flex; flex-direction: column; gap: 0.75rem; }
    .trade-form h3 { margin: 0; font-size: 1rem; }
    .form-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 0.75rem; }
    .form-actions { display: flex; gap: 0.5rem; }
    .field-error { color: var(--danger, #dc2626); font-size: 0.75rem; }
    .table-wrap { overflow-x: auto; border: 1px solid var(--border-subtle, rgba(128,128,128,0.25)); border-radius: var(--radius-md, 8px); }
    .trades-table { width: 100%; border-collapse: collapse; min-width: 560px; font-size: 0.875rem; }
    .trades-table th, .trades-table td { padding: 0.65rem 0.875rem; text-align: left; border-bottom: 1px solid var(--border-subtle, rgba(128,128,128,0.18)); }
    .trades-table tbody tr:last-child td { border-bottom: none; }
    .badge { display: inline-block; padding: 0.15rem 0.5rem; border-radius: 999px; font-size: 0.75rem; font-weight: 500; }
    .badge-manual { background: rgba(37,99,235,0.12); color: var(--accent, #2563eb); }
    .badge-readonly { background: rgba(128,128,128,0.18); color: var(--text-secondary, inherit); }
    .pos { color: var(--success, #16a34a); }
    .neg { color: var(--danger, #dc2626); }
    .muted { color: var(--text-secondary, inherit); }
    .pager { display: flex; align-items: center; justify-content: flex-end; gap: 0.75rem; font-size: 0.875rem; }
    .modal-backdrop { position: fixed; inset: 0; background: rgba(0,0,0,0.45); display: grid; place-items: center; z-index: 50; padding: 1rem; }
    .modal-card { background: var(--bg-surface, #fff); border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); border-radius: var(--radius-md, 8px); padding: 1.25rem; max-width: 400px; width: 100%; }
    .modal-card h3 { margin: 0 0 0.5rem; }
  `,
})
export class TradesPanelComponent {
  readonly facade = inject(JournalFacade);
  readonly i18n = inject(I18nService);
  readonly pageSize = 20;

  readonly filterSymbol = signal('');
  readonly filterDirection = signal<TradeDirection | ''>('');
  readonly filterSource = signal('');
  readonly offset = signal(0);

  readonly formOpen = signal(false);
  readonly editingTradeId = signal<string | null>(null);
  readonly form = signal<TradeFormModel>(createEmptyTradeForm());
  readonly clientErrors = signal<Record<string, string>>({});
  readonly saving = signal(false);
  readonly confirmDelete = signal<ManualTradeDto | null>(null);

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.confirmDelete()) {
      this.confirmDelete.set(null);
    }
  }

  isManual(trade: ManualTradeDto): boolean {
    return trade.source.toLowerCase() === 'manual';
  }

  pageNumber(): number {
    return Math.floor(this.offset() / this.pageSize) + 1;
  }

  applyFilters(): void {
    this.offset.set(0);
    void this.facade.loadTrades(this.buildQuery());
  }

  clearFilters(): void {
    this.filterSymbol.set('');
    this.filterDirection.set('');
    this.filterSource.set('');
    this.offset.set(0);
    void this.facade.loadTrades(this.buildQuery());
  }

  prevPage(): void {
    this.offset.set(Math.max(0, this.offset() - this.pageSize));
    void this.facade.loadTrades(this.buildQuery());
  }

  nextPage(): void {
    this.offset.set(this.offset() + this.pageSize);
    void this.facade.loadTrades(this.buildQuery());
  }

  openCreateForm(): void {
    this.editingTradeId.set(null);
    this.form.set(createEmptyTradeForm());
    this.clientErrors.set({});
    this.facade.clearErrors();
    this.formOpen.set(true);
  }

  openEditForm(trade: ManualTradeDto): void {
    if (!this.isManual(trade)) {
      return;
    }
    this.editingTradeId.set(trade.id);
    this.form.set({
      symbol: trade.symbol,
      direction: trade.direction,
      volume: String(trade.volume),
      openPrice: trade.openPrice !== null ? String(trade.openPrice) : '',
      closePrice: trade.closePrice !== null ? String(trade.closePrice) : '',
      openedAtLocal: trade.openedAtUtc.slice(0, 16),
      closedAtLocal: trade.closedAtUtc ? trade.closedAtUtc.slice(0, 16) : '',
      realizedPnl: trade.realizedPnl !== null ? String(trade.realizedPnl) : '',
      commission: trade.commission !== null ? String(trade.commission) : '',
      swap: trade.swap !== null ? String(trade.swap) : '',
      currency: trade.currency ?? '',
    });
    this.clientErrors.set({});
    this.facade.clearErrors();
    this.formOpen.set(true);
  }

  closeForm(): void {
    this.formOpen.set(false);
    this.editingTradeId.set(null);
    this.clientErrors.set({});
  }

  patchForm<K extends keyof TradeFormModel>(key: K, value: TradeFormModel[K]): void {
    this.form.update((curr) => ({ ...curr, [key]: value }));
  }

  async submitForm(): Promise<void> {
    const errors = validateTradeForm(this.form());
    this.clientErrors.set(errors);
    if (Object.keys(errors).length > 0) {
      return;
    }

    const req = this.toRequest(this.form());
    this.saving.set(true);
    const id = this.editingTradeId();
    const ok = id
      ? await this.facade.updateTrade(id, req)
      : await this.facade.createTrade(req);
    this.saving.set(false);

    if (ok) {
      this.closeForm();
    }
  }

  async executeDelete(tradeId: string): Promise<void> {
    this.saving.set(true);
    const ok = await this.facade.deleteTrade(tradeId);
    this.saving.set(false);
    if (ok) {
      this.confirmDelete.set(null);
    }
  }

  private buildQuery(): TradeListQuery {
    return {
      symbol: this.filterSymbol().trim() || undefined,
      direction: this.filterDirection() || undefined,
      source: this.filterSource() || undefined,
      limit: this.pageSize,
      offset: this.offset(),
    };
  }

  private toRequest(f: TradeFormModel): UpsertManualTradeRequest {
    const num = (v: string | number | null | undefined): number | null => {
      if (v === null || v === undefined) {
        return null;
      }
      const s = String(v).trim();
      return s === '' ? null : Number(s);
    };
    return {
      symbol: f.symbol.trim().toUpperCase(),
      direction: f.direction,
      volume: Number(f.volume),
      openPrice: num(f.openPrice),
      closePrice: num(f.closePrice),
      openedAtUtc: new Date(f.openedAtLocal).toISOString(),
      closedAtUtc: f.closedAtLocal ? new Date(f.closedAtLocal).toISOString() : null,
      realizedPnl: num(f.realizedPnl),
      commission: num(f.commission),
      swap: num(f.swap),
      currency: f.currency.trim() ? f.currency.trim().toUpperCase() : null,
    };
  }
}
