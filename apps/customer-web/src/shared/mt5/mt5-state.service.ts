import { Injectable, computed, inject, signal } from '@angular/core';
import { AuthService } from '../../app/core/auth.service';
import { Mt5AccountDto, Mt5ApiClient, Mt5OverviewDto } from './mt5-api.client';

@Injectable({ providedIn: 'root' })
export class Mt5StateService {
  private readonly api = inject(Mt5ApiClient);
  private readonly auth = inject(AuthService);

  private readonly _accounts = signal<Mt5AccountDto[]>([]);
  private readonly _overview = signal<Mt5OverviewDto | null>(null);
  private readonly _loading = signal(false);

  readonly accounts = this._accounts.asReadonly();
  readonly overview = this._overview.asReadonly();
  readonly loading = this._loading.asReadonly();

  readonly activeAccount = computed<Mt5AccountDto | null>(() => {
    const list = this._accounts();
    return list.find((a) => a.isActive) ?? list[0] ?? null;
  });

  refreshAccounts(loadOverview = false): void {
    if (!this.auth.user()) {
      this._accounts.set([]);
      this._overview.set(null);
      return;
    }

    this._loading.set(true);
    this.api.listAccounts().subscribe({
      next: (res) => {
        const list = res.accounts ?? [];
        this._accounts.set(list);
        this._loading.set(false);
        const active = list.find((a) => a.isActive) ?? list[0] ?? null;
        if (loadOverview && active) {
          this.refreshOverview(active.id);
        } else if (!active) {
          this._overview.set(null);
        }
      },
      error: () => {
        this._loading.set(false);
      },
    });
  }

  refreshOverview(accountId?: string): void {
    const targetId = accountId ?? this.activeAccount()?.id;
    if (!targetId) {
      this._overview.set(null);
      return;
    }

    this.api.getOverview(targetId).subscribe({
      next: (ov) => {
        this._overview.set(ov);
        this._accounts.update((list) =>
          list.map((a) => (a.id === ov.account.id ? ov.account : a)),
        );
      },
      error: () => {
        // Leave last known overview intact during transient errors.
      },
    });
  }

  switchAccount(accountId: string, onDone?: () => void): void {
    this.api.activate(accountId).subscribe({
      next: () => {
        this.refreshAccounts(true);
        onDone?.();
      },
    });
  }
}
