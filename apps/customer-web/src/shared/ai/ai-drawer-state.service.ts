import { Injectable, signal } from '@angular/core';

export interface AiDrawerPrefill {
  symbol?: string;
  targetDate?: string;
  currencies?: string;
  question?: string;
  autoRun?: boolean;
}

@Injectable({ providedIn: 'root' })
export class AiDrawerStateService {
  readonly open = signal(false);
  readonly prefill = signal<AiDrawerPrefill | null>(null);

  openWith(prefill?: AiDrawerPrefill): void {
    if (prefill) {
      this.prefill.set({ ...prefill });
    }
    this.open.set(true);
  }

  close(): void {
    this.open.set(false);
  }

  toggle(): void {
    this.open.update((v) => !v);
  }

  consumePrefill(): AiDrawerPrefill | null {
    const current = this.prefill();
    this.prefill.set(null);
    return current;
  }
}
