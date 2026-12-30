import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, HostListener, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { SkeletonComponent } from '../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../shared/ui/state-message/state-message.component';
import { BrokerFacade } from '../broker.facade';
import { BrokerAccountMode, BrokerConnectionDto } from '../types/broker.types';

export interface BrokerFormModel {
  platform: string;
  broker: string;
  server: string;
  externalAccountId: string;
  accountMode: BrokerAccountMode;
  credentialKey: string;
}

export function createEmptyBrokerForm(): BrokerFormModel {
  return {
    platform: 'mt5',
    broker: '',
    server: '',
    externalAccountId: '',
    accountMode: 'demo',
    credentialKey: '',
  };
}

export function validateBrokerForm(form: BrokerFormModel): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!form.platform.trim()) errors['platform'] = 'Platform is required.';
  if (!form.broker.trim()) errors['broker'] = 'Broker name is required.';
  if (!form.server.trim()) errors['server'] = 'Server is required.';
  if (!form.externalAccountId.trim()) errors['externalAccountId'] = 'Account ID is required.';
  const key = form.credentialKey.trim();
  if (key && key.length < 12) {
    errors['credentialKey'] = 'Credential key must be at least 12 characters.';
  }
  return errors;
}

@Component({
  selector: 'app-broker-page',
  standalone: true,
  imports: [DatePipe, FormsModule, SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="broker-page">
      <header class="broker-header">
        <div>
          <h1>{{ i18n.t('module.broker.name') }}</h1>
          <p class="subtitle">{{ i18n.t('module.broker.pageDescription') }}</p>
        </div>
        <button type="button" class="btn-primary" (click)="openConnectForm()">
          {{ i18n.t('broker.connect') }}
        </button>
      </header>

      @if (facade.success(); as msg) {
        <div class="banner success" role="status" aria-live="polite">{{ msg }}</div>
      }

      @if (facade.error(); as msg) {
        <app-state-message
          tone="error"
          [title]="i18n.t('module.broker.name')"
          [message]="msg"
          [actionLabel]="i18n.t('broker.retry')"
          (action)="facade.load()"
        />
      }

      @if (formOpen()) {
        <form class="panel" (ngSubmit)="submitConnect()" novalidate>
          <h2 class="panel-title">Connect broker account</h2>
          <div class="form-grid">
            <label class="field">
              <span>Platform *</span>
              <select name="platform" [ngModel]="form().platform" (ngModelChange)="patch('platform', $event)">
                <option value="mt5">MT5</option>
                <option value="mt4">MT4</option>
                <option value="ctrader">cTrader</option>
              </select>
            </label>
            <label class="field">
              <span>Account mode *</span>
              <select name="accountMode" [ngModel]="form().accountMode" (ngModelChange)="patch('accountMode', $event)">
                <option value="demo">Demo</option>
                <option value="live">Live</option>
              </select>
            </label>
            <label class="field">
              <span>Broker name *</span>
              <input type="text" name="broker" placeholder="TradeQuo" [ngModel]="form().broker" (ngModelChange)="patch('broker', $event)" />
              @if (formErrors()['broker']; as err) {
                <span class="err" role="alert">{{ err }}</span>
              }
            </label>
            <label class="field">
              <span>Server *</span>
              <input type="text" name="server" placeholder="TradeQuo-Server" [ngModel]="form().server" (ngModelChange)="patch('server', $event)" />
              @if (formErrors()['server']; as err) {
                <span class="err" role="alert">{{ err }}</span>
              }
            </label>
            <label class="field">
              <span>Account ID *</span>
              <input type="text" name="externalAccountId" placeholder="12345678" [ngModel]="form().externalAccountId" (ngModelChange)="patch('externalAccountId', $event)" />
              @if (formErrors()['externalAccountId']; as err) {
                <span class="err" role="alert">{{ err }}</span>
              }
            </label>
            <label class="field">
              <span>Credential key (optional, min 12 chars)</span>
              <input type="password" name="credentialKey" autocomplete="new-password" [ngModel]="form().credentialKey" (ngModelChange)="patch('credentialKey', $event)" />
              @if (formErrors()['credentialKey']; as err) {
                <span class="err" role="alert">{{ err }}</span>
              }
            </label>
          </div>
          <p class="security-note">For your security, credential keys are hashed immediately and never displayed again.</p>
          <div class="actions">
            <button type="submit" class="btn-primary" [disabled]="facade.saving()">
              {{ facade.saving() ? i18n.t('broker.saving') : i18n.t('broker.save') }}
            </button>
            <button type="button" class="btn-secondary" (click)="closeConnectForm()" [disabled]="facade.saving()">
              {{ i18n.t('broker.cancel') }}
            </button>
          </div>
        </form>
      }

      @if (facade.loading()) {
        <div class="loading-stack" aria-live="polite">
          <app-skeleton height="96px" />
          <app-skeleton height="96px" />
        </div>
      } @else if (facade.connections().length === 0) {
        <app-state-message
          [title]="i18n.t('broker.emptyTitle')"
          [message]="i18n.t('broker.emptyMessage')"
        />
      } @else {
        <div class="cards-grid">
          @for (conn of facade.connections(); track conn.id) {
            <article class="panel conn-card">
              <div class="card-head">
                <div>
                  <h2 class="conn-title">{{ conn.broker }}</h2>
                  <p class="conn-meta">{{ conn.platform.toUpperCase() }} · {{ conn.server }} · #{{ conn.externalAccountId }}</p>
                </div>
                <span class="pill" [class.active]="conn.status === 'active'" [class.off]="conn.status !== 'active'">
                  {{ conn.status === 'active' ? 'Active' : 'Disconnected' }}
                </span>
              </div>

              <dl class="conn-details">
                <div>
                  <dt>Mode</dt>
                  <dd>{{ conn.accountMode.toUpperCase() }}</dd>
                </div>
                <div>
                  <dt>Credential key</dt>
                  <dd>{{ conn.hasCredentialKey ? 'Stored (hashed)' : 'None' }}</dd>
                </div>
                <div>
                  <dt>Last sync</dt>
                  <dd>{{ conn.lastSyncAtUtc ? (conn.lastSyncAtUtc | date: 'short') : 'Never' }}</dd>
                </div>
              </dl>

              <div class="actions">
                <button type="button" class="btn-secondary" (click)="openRotate(conn)">
                  {{ i18n.t('broker.rotateKey') }}
                </button>
                @if (conn.status === 'active') {
                  <button type="button" class="btn-secondary" (click)="confirmAction.set({ type: 'disconnect', conn })">
                    {{ i18n.t('broker.disconnect') }}
                  </button>
                }
                <button type="button" class="btn-danger-outline" (click)="confirmAction.set({ type: 'delete', conn })">
                  {{ i18n.t('broker.delete') }}
                </button>
              </div>
            </article>
          }
        </div>
      }

      @if (rotatingTarget(); as target) {
        <div class="modal-backdrop" (click)="rotatingTarget.set(null)">
          <div class="modal-card" role="dialog" aria-modal="true" aria-label="Rotate credential key" (click)="$event.stopPropagation()">
            <h3>Rotate key — {{ target.broker }}</h3>
            <label class="field">
              <span>New credential key (min 12 chars)</span>
              <input type="password" name="newKey" autocomplete="new-password" [ngModel]="newKey()" (ngModelChange)="newKey.set($event)" />
              @if (rotateError(); as err) {
                <span class="err" role="alert">{{ err }}</span>
              }
            </label>
            <div class="actions">
              <button type="button" class="btn-primary" [disabled]="facade.saving()" (click)="submitRotate(target.id)">
                Save new key
              </button>
              <button type="button" class="btn-secondary" (click)="rotatingTarget.set(null)">
                Cancel
              </button>
            </div>
          </div>
        </div>
      }

      @if (confirmAction(); as act) {
        <div class="modal-backdrop" (click)="confirmAction.set(null)">
          <div class="modal-card" role="dialog" aria-modal="true" [attr.aria-label]="act.type === 'disconnect' ? 'Disconnect account' : 'Delete account'" (click)="$event.stopPropagation()">
            <h3>{{ act.type === 'disconnect' ? 'Disconnect account?' : 'Delete connection?' }}</h3>
            <p class="subtitle">
              {{ act.type === 'disconnect'
                ? 'This clears the stored credential key and stops future syncing. Past trades are preserved.'
                : 'Accounts with synced trades cannot be deleted — disconnect them instead.' }}
            </p>
            <div class="actions">
              <button type="button" class="btn-danger" [disabled]="facade.saving()" (click)="executeConfirm()">
                {{ act.type === 'disconnect' ? 'Disconnect' : 'Delete' }}
              </button>
              <button type="button" class="btn-secondary" (click)="confirmAction.set(null)">
                Cancel
              </button>
            </div>
          </div>
        </div>
      }
    </section>
  `,
  styles: `
    .broker-page { display: flex; flex-direction: column; gap: 1rem; padding: 1.5rem; max-width: 1100px; margin: 0 auto; }
    .broker-header { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-start; gap: 0.75rem; }
    .broker-header h1 { margin: 0; font-size: 1.5rem; font-weight: 600; }
    .subtitle { margin: 0.25rem 0 0; color: var(--text-secondary, inherit); font-size: 0.9rem; }
    .panel { padding: 1.125rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.25)); border-radius: 12px; background: var(--bg-surface, transparent); display: flex; flex-direction: column; gap: 0.875rem; }
    .panel-title { margin: 0; font-size: 1.05rem; }
    .form-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 0.75rem; }
    .field { display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8125rem; color: var(--text-secondary, inherit); }
    input, select { padding: 0.5rem 0.65rem; border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); border-radius: 8px; background: var(--bg-surface, transparent); color: var(--text-primary, inherit); font: inherit; min-height: 40px; }
    .security-note { margin: 0; font-size: 0.8125rem; color: var(--text-secondary, inherit); }
    .banner { padding: 0.75rem 1rem; border-radius: 8px; font-size: 0.875rem; }
    .banner.success { background: rgba(22,163,74,0.12); border: 1px solid rgba(22,163,74,0.35); color: var(--success, #16a34a); }
    .err { color: var(--danger, #dc2626); font-size: 0.75rem; }
    .loading-stack { display: flex; flex-direction: column; gap: 0.75rem; }
    .cards-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 0.875rem; }
    .card-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.5rem; }
    .conn-title { margin: 0; font-size: 1.05rem; }
    .conn-meta { margin: 0.2rem 0 0; font-size: 0.8125rem; color: var(--text-secondary, inherit); }
    .pill { font-size: 0.72rem; font-weight: 600; padding: 0.2rem 0.6rem; border-radius: 999px; border: 1px solid transparent; }
    .pill.active { background: rgba(22,163,74,0.12); border-color: rgba(22,163,74,0.3); color: var(--success, #16a34a); }
    .pill.off { background: rgba(128,128,128,0.15); border-color: rgba(128,128,128,0.3); color: var(--text-secondary, inherit); }
    .conn-details { margin: 0; display: grid; grid-template-columns: repeat(3, 1fr); gap: 0.5rem; font-size: 0.8125rem; }
    .conn-details dt { color: var(--text-secondary, inherit); }
    .conn-details dd { margin: 0.15rem 0 0; font-weight: 600; }
    .actions { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .btn-primary, .btn-secondary, .btn-danger, .btn-danger-outline { min-height: 40px; padding: 0.45rem 0.9rem; border-radius: 8px; font: inherit; font-size: 0.875rem; font-weight: 600; cursor: pointer; border: 1px solid transparent; }
    .btn-primary { background: var(--accent, #2563eb); color: #fff; }
    .btn-secondary { background: var(--bg-surface, transparent); border-color: var(--border-subtle, rgba(128,128,128,0.35)); color: var(--text-primary, inherit); }
    .btn-danger { background: var(--danger, #dc2626); color: #fff; }
    .btn-danger-outline { background: transparent; border-color: rgba(220,38,38,0.45); color: var(--danger, #dc2626); }
    .modal-backdrop { position: fixed; inset: 0; background: rgba(0,0,0,0.45); display: grid; place-items: center; padding: 1rem; z-index: 50; }
    .modal-card { background: var(--bg-surface, #fff); border: 1px solid var(--border-subtle, rgba(128,128,128,0.35)); border-radius: 12px; padding: 1.25rem; max-width: 420px; width: 100%; display: flex; flex-direction: column; gap: 0.75rem; }
    .modal-card h3 { margin: 0; }
    button:focus-visible, input:focus-visible, select:focus-visible { outline: 2px solid var(--accent, #2563eb); outline-offset: 2px; }
    @media (max-width: 640px) {
      .broker-page { padding: 1rem; }
      .btn-primary, .btn-secondary, .btn-danger, .btn-danger-outline { min-height: 44px; }
      .conn-details { grid-template-columns: 1fr 1fr; }
    }
    @media (prefers-reduced-motion: reduce) {
      * { transition-duration: 0.01ms !important; animation-duration: 0.01ms !important; }
    }
  `,
})
export class BrokerPageComponent implements OnInit {
  readonly facade = inject(BrokerFacade);
  readonly i18n = inject(I18nService);

  readonly formOpen = signal(false);
  readonly form = signal<BrokerFormModel>(createEmptyBrokerForm());
  readonly formErrors = signal<Record<string, string>>({});

  readonly rotatingTarget = signal<BrokerConnectionDto | null>(null);
  readonly newKey = signal('');
  readonly rotateError = signal<string | null>(null);

  readonly confirmAction = signal<{ type: 'disconnect' | 'delete'; conn: BrokerConnectionDto } | null>(null);

  ngOnInit(): void {
    void this.facade.load();
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.confirmAction()) this.confirmAction.set(null);
    else if (this.rotatingTarget()) this.rotatingTarget.set(null);
  }

  openConnectForm(): void {
    this.form.set(createEmptyBrokerForm());
    this.formErrors.set({});
    this.facade.clearMessages();
    this.formOpen.set(true);
  }

  closeConnectForm(): void {
    this.formOpen.set(false);
    this.formErrors.set({});
  }

  patch<K extends keyof BrokerFormModel>(key: K, value: BrokerFormModel[K]): void {
    this.form.update((curr) => ({ ...curr, [key]: value }));
  }

  async submitConnect(): Promise<void> {
    const errs = validateBrokerForm(this.form());
    this.formErrors.set(errs);
    if (Object.keys(errs).length > 0) return;

    const f = this.form();
    const ok = await this.facade.create({
      platform: f.platform.trim().toLowerCase(),
      broker: f.broker.trim(),
      server: f.server.trim(),
      externalAccountId: f.externalAccountId.trim(),
      accountMode: f.accountMode,
      credentialKey: f.credentialKey.trim() || null,
    });
    if (ok) {
      this.closeConnectForm();
      this.form.set(createEmptyBrokerForm());
    }
  }

  openRotate(conn: BrokerConnectionDto): void {
    this.newKey.set('');
    this.rotateError.set(null);
    this.rotatingTarget.set(conn);
  }

  async submitRotate(id: string): Promise<void> {
    const key = this.newKey().trim();
    if (key.length < 12) {
      this.rotateError.set('Credential key must be at least 12 characters.');
      return;
    }
    this.rotateError.set(null);
    const ok = await this.facade.rotateKey(id, { credentialKey: key });
    if (ok) {
      this.newKey.set('');
      this.rotatingTarget.set(null);
    }
  }

  async executeConfirm(): Promise<void> {
    const act = this.confirmAction();
    if (!act) return;
    const ok = act.type === 'disconnect'
      ? await this.facade.disconnect(act.conn.id)
      : await this.facade.delete(act.conn.id);
    if (ok) {
      this.confirmAction.set(null);
    }
  }
}
