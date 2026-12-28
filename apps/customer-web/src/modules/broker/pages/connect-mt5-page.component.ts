import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Mt5AccountDto, Mt5ApiClient, PairingKeyResponse } from '../../../shared/mt5/mt5-api.client';
import { Mt5StateService } from '../../../shared/mt5/mt5-state.service';
import { Mt5SetupGuideComponent } from '../components/mt5-setup-guide.component';
import { IconComponent } from '../../../shared/ui/icon/icon.component';

@Component({
  selector: 'app-connect-mt5-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, IconComponent, Mt5SetupGuideComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="connect-page">
      <header class="page-head">
        <div>
          <h1>Connect MetaTrader 5</h1>
          <p class="subtitle">
            Pair one or more Demo or Real MT5 accounts using the unified TradingClubBridge Expert Advisor.
          </p>
        </div>
        <a routerLink="/broker" class="btn secondary">Go to Trading &amp; Accounts</a>
      </header>

      <section class="card key-card">
        <h2>Generate Pairing API Key</h2>
        <div class="key-form">
          <input
            type="text"
            class="input"
            placeholder="Account nickname (e.g. Demo Scalping)"
            [ngModel]="nickname()"
            (ngModelChange)="nickname.set($event)"
          />
          <button type="button" class="btn primary" [disabled]="generating()" (click)="generateKey()">
            {{ generating() ? 'Generating...' : 'Generate API Key' }}
          </button>
        </div>

        @if (error()) {
          <p class="error-text" role="alert">{{ error() }}</p>
        }

        @if (pairing(); as p) {
          <div class="secret-box">
            <div class="copy-row">
              <div>
                <div class="field-label">One-Time API Key (paste into InpApiKey — won't be shown again)</div>
                <code class="mono">{{ p.apiKey }}</code>
              </div>
              <button type="button" class="btn small" (click)="copy(p.apiKey, 'key')">
                {{ copied() === 'key' ? 'Copied!' : 'Copy Key' }}
              </button>
            </div>

            <div class="copy-row">
              <div>
                <div class="field-label">Allow WebRequest URL</div>
                <code class="mono">{{ p.webRequestUrl }}</code>
              </div>
              <button type="button" class="btn small" (click)="copy(p.webRequestUrl, 'url')">
                {{ copied() === 'url' ? 'Copied!' : 'Copy URL' }}
              </button>
            </div>

            <div class="download-row">
              <button type="button" class="btn primary" (click)="downloadBridge()">
                <app-icon name="arrow-right" [size]="15" />
                <span>Download TradingClubBridge.ex5</span>
              </button>
              <span class="hint">Compiled Expert Advisor ready for MQL5/Experts/</span>
            </div>
          </div>

          <div class="status-banner" [class.connected]="connectedAccount()?.status === 'Running'">
            @if (connectedAccount(); as acc) {
              @if (acc.status === 'Running') {
                <span class="dot running"></span>
                <span>
                  <strong>Connected:</strong> Account #{{ acc.accountLogin }} on {{ acc.brokerServer }}
                  ({{ acc.accountType }} · {{ acc.balance | number:'1.2-2' }} {{ acc.currency }})
                </span>
                <a routerLink="/broker" class="btn small primary">Start Trading</a>
              } @else {
                <span class="dot waiting"></span>
                <span>Waiting for MT5 heartbeat... attach TradingClubBridge to any chart and click OK.</span>
              }
            }
          </div>
        }
      </section>

      <app-mt5-setup-guide
        [webRequestUrl]="pairing()?.webRequestUrl || defaultWebRequestUrl"
        [apiKey]="pairing()?.apiKey || null"
        (copyValue)="copy($event.value, $event.kind)"
      />
    </div>
  `,
  styles: [
    `
      .connect-page { display: flex; flex-direction: column; gap: var(--space-5); max-width: 1080px; margin: 0 auto; }
      .page-head { display: flex; justify-content: space-between; align-items: flex-start; gap: var(--space-4); flex-wrap: wrap; }
      h1 { margin: 0; font-size: var(--font-2xl); }
      h2 { margin: 0 0 var(--space-3); font-size: var(--font-lg); }
      h3 { margin: var(--space-2) 0 var(--space-1); font-size: var(--font-md); }
      .subtitle { margin: 4px 0 0; font-size: var(--font-sm); color: var(--text-secondary); }
      .card { padding: var(--space-5); border-radius: var(--radius-lg); border: 1px solid var(--border-subtle); background: var(--bg-surface); }
      .key-form { display: flex; gap: var(--space-3); flex-wrap: wrap; }
      .input { flex: 1; min-width: 240px; min-height: 40px; padding: 0 var(--space-3); border-radius: var(--radius-sm); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); }
      .btn { display: inline-flex; align-items: center; justify-content: center; gap: 6px; min-height: 40px; padding: 0 var(--space-4); border-radius: var(--radius-sm); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); font-size: var(--font-xs); font-weight: 700; cursor: pointer; text-decoration: none; }
      .btn.primary { background: var(--accent); border-color: var(--accent); color: var(--bg-primary); }
      .btn.small { min-height: 32px; padding: 0 var(--space-3); }
      .btn:disabled { opacity: 0.6; cursor: wait; }
      .secret-box { margin-top: var(--space-4); display: flex; flex-direction: column; gap: var(--space-3); padding: var(--space-4); border-radius: var(--radius-md); background: var(--bg-elevated); border: 1px solid color-mix(in srgb, var(--accent) 35%, var(--border-subtle)); }
      .copy-row { display: flex; justify-content: space-between; align-items: center; gap: var(--space-3); flex-wrap: wrap; }
      .field-label { font-size: 11px; color: var(--text-secondary); margin-bottom: 4px; }
      .mono { font-size: 12px; word-break: break-all; }
      .download-row { display: flex; align-items: center; gap: var(--space-3); flex-wrap: wrap; padding-top: var(--space-2); border-top: 1px solid var(--border-subtle); }
      .hint { font-size: var(--font-xs); color: var(--text-secondary); }
      .status-banner { margin-top: var(--space-4); display: flex; align-items: center; gap: 10px; flex-wrap: wrap; padding: var(--space-3) var(--space-4); border-radius: var(--radius-md); background: var(--bg-elevated); border: 1px solid var(--border-subtle); font-size: var(--font-xs); }
      .status-banner.connected { border-color: color-mix(in srgb, var(--success, #22c55e) 50%, transparent); background: color-mix(in srgb, var(--success, #22c55e) 10%, var(--bg-elevated)); }
      .dot { width: 10px; height: 10px; border-radius: 999px; flex-shrink: 0; }
      .dot.waiting { background: var(--warning, #f59e0b); }
      .dot.running { background: var(--success, #22c55e); }
      .error-text { color: var(--danger, #f7768e); font-size: var(--font-xs); margin: var(--space-2) 0 0; }
    `,
  ],
})
export class ConnectMt5PageComponent {
  private readonly api = inject(Mt5ApiClient);
  private readonly mt5State = inject(Mt5StateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly nickname = signal('');
  protected readonly generating = signal(false);
  protected readonly pairing = signal<PairingKeyResponse | null>(null);
  protected readonly connectedAccount = signal<Mt5AccountDto | null>(null);
  protected readonly copied = signal<'key' | 'url' | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly defaultWebRequestUrl = 'http://127.0.0.1:5280';

  private pollTimer: ReturnType<typeof setInterval> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => this.stopPolling());
  }

  protected generateKey(): void {
    this.generating.set(true);
    this.error.set(null);
    this.api.createPairingKey(this.nickname().trim() || undefined).subscribe({
      next: (res) => {
        this.pairing.set(res);
        this.connectedAccount.set(res.account);
        this.generating.set(false);
        this.mt5State.refreshAccounts(false);
        this.startPolling(res.account.id);
      },
      error: () => {
        this.error.set('Could not generate pairing key. Please try again.');
        this.generating.set(false);
      },
    });
  }

  protected copy(value: string, kind: 'key' | 'url'): void {
    void navigator.clipboard?.writeText(value);
    this.copied.set(kind);
    setTimeout(() => this.copied.set(null), 1800);
  }

  protected downloadBridge(): void {
    this.error.set(null);
    this.api.downloadBridge().subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = 'TradingClubBridge.ex5';
        a.click();
        URL.revokeObjectURL(url);
      },
      error: (err) => {
        this.error.set(err?.error?.message || 'TradingClubBridge.ex5 is not available on the server yet.');
      },
    });
  }

  private startPolling(accountId: string): void {
    this.stopPolling();
    this.pollTimer = setInterval(() => {
      this.api.listAccounts().subscribe({
        next: (res) => {
          const match = (res.accounts ?? []).find((a) => a.id === accountId);
          if (match) {
            this.connectedAccount.set(match);
            this.mt5State.refreshAccounts(false);
          }
        },
      });
    }, 3000);
  }

  private stopPolling(): void {
    if (this.pollTimer) {
      clearInterval(this.pollTimer);
      this.pollTimer = null;
    }
  }
}
