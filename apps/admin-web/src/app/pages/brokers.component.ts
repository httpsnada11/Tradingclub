import { CommonModule } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { AdminMt5Account, ApiService } from '../core/api.service';

@Component({
  selector: 'app-brokers',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="page">
      <div style="display:flex;justify-content:space-between;align-items:center;gap:12px;flex-wrap:wrap;margin-bottom:16px;">
        <div>
          <h1>Broker Connectors (MT5)</h1>
          <p class="subtitle">Live MT5 terminal telemetry from PostgreSQL (API keys and credentials are never exposed).</p>
        </div>
        <button type="button" class="btn" (click)="refresh()" [disabled]="loading()">
          {{ loading() ? 'Refreshing...' : 'Refresh' }}
        </button>
      </div>

      @if (error()) {
        <div class="card" style="border-color:#b42318;margin-bottom:16px;">
          <div class="note" style="color:#f7768e;">{{ error() }}</div>
        </div>
      }

      <div class="grid">
        <div class="card">
          <div class="label">Total Linked MT5 Accounts</div>
          <div class="value">{{ accounts().length }}</div>
          <div class="note">{{ realCount() }} Real · {{ demoCount() }} Demo</div>
        </div>
        <div class="card">
          <div class="label">Running Terminals</div>
          <div class="value">{{ runningCount() }}</div>
          <div class="note">
            <span class="badge success">heartbeat &le; 30s</span>
          </div>
        </div>
        <div class="card">
          <div class="label">Stale / Offline</div>
          <div class="value">{{ staleOrOfflineCount() }}</div>
          <div class="note">
            <span class="badge warning">monitoring</span>
          </div>
        </div>
        <div class="card">
          <div class="label">Algo Trading Enabled</div>
          <div class="value">{{ algoEnabledCount() }}</div>
          <div class="note">Ready for web execution</div>
        </div>
      </div>

      <div class="card" style="margin-top:16px;">
        <div class="label" style="margin-bottom:10px;">Connected Accounts</div>
        @if (accounts().length === 0) {
          <div class="note">No MT5 accounts have been connected yet.</div>
        } @else {
          <div style="overflow-x:auto;">
            <table style="width:100%;border-collapse:collapse;font-size:13px;">
              <thead>
                <tr style="text-align:left;border-bottom:1px solid rgba(128,128,128,0.25);">
                  <th style="padding:8px;">User ID</th>
                  <th style="padding:8px;">Nickname</th>
                  <th style="padding:8px;">Login / Server</th>
                  <th style="padding:8px;">Type</th>
                  <th style="padding:8px;">Status</th>
                  <th style="padding:8px;">Balance / Equity</th>
                  <th style="padding:8px;">Algo</th>
                  <th style="padding:8px;">Max Lot</th>
                  <th style="padding:8px;">Key Prefix</th>
                  <th style="padding:8px;">Last Heartbeat (UTC)</th>
                </tr>
              </thead>
              <tbody>
                @for (a of accounts(); track a.id) {
                  <tr style="border-bottom:1px solid rgba(128,128,128,0.12);">
                    <td style="padding:8px;"><code>{{ a.userId.slice(0, 10) }}</code></td>
                    <td style="padding:8px;"><strong>{{ a.nickname }}</strong></td>
                    <td style="padding:8px;">#{{ a.accountLogin ?? 'Pending' }} · {{ a.brokerServer || '—' }}</td>
                    <td style="padding:8px;">
                      <span class="badge" [ngClass]="a.accountType === 'Real' ? 'danger' : 'info'">
                        {{ a.accountType }}
                      </span>
                    </td>
                    <td style="padding:8px;">
                      <span
                        class="badge"
                        [ngClass]="a.status === 'Running' ? 'success' : (a.status === 'Stale' ? 'warning' : 'danger')"
                      >
                        {{ a.status }}
                      </span>
                    </td>
                    <td style="padding:8px;">
                      {{ a.balance | number:'1.2-2' }} / {{ a.equity | number:'1.2-2' }} {{ a.currency }}
                    </td>
                    <td style="padding:8px;">{{ a.tradeAllowed ? 'ON' : 'OFF' }}</td>
                    <td style="padding:8px;">{{ a.maxLotSize }}</td>
                    <td style="padding:8px;"><code>{{ a.apiKeyPrefix }}</code></td>
                    <td style="padding:8px;">{{ a.lastHeartbeatAtUtc ? (a.lastHeartbeatAtUtc | date:'short':'UTC') : 'Never' }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </div>
  `,
})
export class BrokersComponent implements OnInit {
  private readonly api = inject(ApiService);

  readonly accounts = signal<AdminMt5Account[]>([]);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  readonly runningCount = computed(() => this.accounts().filter((a) => a.status === 'Running').length);
  readonly staleOrOfflineCount = computed(() => this.accounts().filter((a) => a.status !== 'Running').length);
  readonly realCount = computed(() => this.accounts().filter((a) => a.accountType === 'Real').length);
  readonly demoCount = computed(() => this.accounts().filter((a) => a.accountType === 'Demo').length);
  readonly algoEnabledCount = computed(() => this.accounts().filter((a) => a.tradeAllowed).length);

  ngOnInit(): void {
    this.refresh();
  }

  refresh(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.getAdminMt5Accounts().subscribe({
      next: (res) => {
        this.accounts.set(res.accounts ?? []);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(err?.error?.message || 'Failed to load MT5 accounts.');
        this.loading.set(false);
      },
    });
  }
}
