import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Mt5StateService } from '../../../shared/mt5/mt5-state.service';
import { IconComponent } from '../../../shared/ui/icon/icon.component';

@Component({
  selector: 'app-mt5-account-switcher',
  standalone: true,
  imports: [CommonModule, RouterLink, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="switcher">
      @if (state.activeAccount(); as acc) {
        <button
          type="button"
          class="switcher-btn"
          [attr.aria-expanded]="open()"
          (click)="open.set(!open())"
        >
          <span class="dot" [attr.data-status]="acc.status"></span>
          <span class="acc-main">
            <span class="acc-label">
              #{{ acc.accountLogin ?? 'Pending' }}
              <span class="tier-badge" [attr.data-type]="acc.accountType">{{ acc.accountType }}</span>
            </span>
            <span class="acc-bal">{{ acc.balance | number:'1.2-2' }} {{ acc.currency }}</span>
          </span>
          <app-icon name="chevron-down" [size]="14" />
        </button>

        @if (open()) {
          <div class="dropdown" role="menu">
            <div class="drop-title">MT5 Accounts</div>
            @for (item of state.accounts(); track item.id) {
              <button
                type="button"
                class="drop-item"
                [class.active]="item.isActive"
                (click)="select(item.id)"
              >
                <span class="dot" [attr.data-status]="item.status"></span>
                <div class="drop-info">
                  <div class="drop-row">
                    <strong>{{ item.nickname }}</strong>
                    <span class="tier-badge" [attr.data-type]="item.accountType">{{ item.accountType }}</span>
                  </div>
                  <div class="drop-sub">
                    #{{ item.accountLogin ?? 'Unlinked' }} · {{ item.brokerServer || 'Waiting for MT5' }} ·
                    {{ item.balance | number:'1.2-2' }} {{ item.currency }}
                  </div>
                </div>
              </button>
            }
            <div class="drop-actions">
              <a routerLink="/broker" (click)="open.set(false)">Accounts &amp; Trade</a>
              <a routerLink="/connect-mt5" class="connect-link" (click)="open.set(false)">+ Connect MT5</a>
            </div>
          </div>
        }
      } @else {
        <a routerLink="/connect-mt5" class="connect-pill">
          <span class="dot" data-status="Offline"></span>
          <span>+ Connect MT5</span>
        </a>
      }
    </div>
  `,
  styles: [
    `
      :host { position: relative; display: inline-flex; }
      .switcher { position: relative; }
      .switcher-btn, .connect-pill { display: inline-flex; align-items: center; gap: 8px; min-height: 36px; padding: 4px 10px; border-radius: var(--radius-sm); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); font-size: var(--font-xs); text-decoration: none; cursor: pointer; white-space: nowrap; }
      .switcher-btn:hover, .connect-pill:hover { border-color: var(--accent); }
      .acc-main { display: flex; flex-direction: column; align-items: flex-start; line-height: 1.15; }
      .acc-label { display: inline-flex; align-items: center; gap: 5px; font-weight: 700; }
      .acc-bal { font-size: 10px; color: var(--text-secondary); font-variant-numeric: tabular-nums; }
      .dot { width: 8px; height: 8px; border-radius: 999px; flex-shrink: 0; background: var(--text-muted); }
      .dot[data-status='Running'] { background: var(--success, #22c55e); box-shadow: 0 0 0 3px color-mix(in srgb, var(--success, #22c55e) 22%, transparent); }
      .dot[data-status='Stale'] { background: var(--warning, #f59e0b); }
      .dot[data-status='Offline'] { background: var(--danger, #f7768e); opacity: 0.75; }
      .tier-badge { padding: 1px 6px; border-radius: var(--radius-pill); font-size: 9px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.04em; background: color-mix(in srgb, var(--info, #3b82f6) 16%, transparent); color: var(--info, #3b82f6); }
      .tier-badge[data-type='Real'] { background: color-mix(in srgb, var(--danger, #f7768e) 18%, transparent); color: var(--danger, #f7768e); }
      .dropdown { position: absolute; inset-inline-end: 0; top: calc(100% + 6px); width: min(310px, 90vw); padding: 8px; border-radius: var(--radius-md); border: 1px solid var(--border-subtle); background: var(--bg-surface); box-shadow: var(--shadow-md); z-index: 60; display: flex; flex-direction: column; gap: 4px; }
      .drop-title { font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.05em; color: var(--text-muted); padding: 4px 6px; }
      .drop-item { display: flex; align-items: center; gap: 8px; width: 100%; padding: 8px; border: 1px solid transparent; border-radius: var(--radius-sm); background: transparent; color: var(--text-primary); text-align: left; cursor: pointer; }
      .drop-item:hover { background: var(--bg-elevated); }
      .drop-item.active { border-color: color-mix(in srgb, var(--accent) 45%, transparent); background: color-mix(in srgb, var(--accent) 10%, var(--bg-elevated)); }
      .drop-info { min-width: 0; flex: 1; }
      .drop-row { display: flex; align-items: center; justify-content: space-between; gap: 6px; font-size: var(--font-xs); }
      .drop-sub { font-size: 10px; color: var(--text-secondary); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
      .drop-actions { display: flex; justify-content: space-between; padding: 8px 6px 2px; border-top: 1px solid var(--border-subtle); margin-top: 4px; font-size: var(--font-xs); }
      .drop-actions a { color: var(--text-secondary); text-decoration: none; font-weight: 600; }
      .drop-actions a.connect-link { color: var(--accent); }
      @media (max-width: 640px) { .acc-bal { display: none; } }
    `,
  ],
})
export class Mt5AccountSwitcherComponent implements OnInit {
  protected readonly state = inject(Mt5StateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly open = signal(false);

  ngOnInit(): void {
    this.state.refreshAccounts(false);
    const timer = setInterval(() => this.state.refreshAccounts(false), 10_000);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  protected select(accountId: string): void {
    this.open.set(false);
    this.state.switchAccount(accountId);
  }
}
