import { Injectable, inject, signal } from '@angular/core';
import { ApiClient } from '../../shared/http/api-client';

export type ModuleAccessState = 'available' | 'locked';

export interface ModuleCatalogItem {
  id: string;
  state: ModuleAccessState;
  reason?: string | null;
}

@Injectable({ providedIn: 'root' })
export class ModuleAccessService {
  private readonly api = inject(ApiClient);
  private readonly access = signal<ReadonlyMap<string, ModuleCatalogItem>>(new Map());
  private loading = false;

  readonly catalog = this.access.asReadonly();

  load(): void {
    if (this.loading) {
      return;
    }

    this.loading = true;
    this.api.get<ModuleCatalogItem[]>('/modules').subscribe({
      next: (items) => {
        this.access.set(new Map(items.map((item) => [item.id, item])));
        this.loading = false;
      },
      error: () => {
        this.loading = false;
      },
    });
  }

  isLocked(id: string): boolean {
    return this.access().get(id)?.state === 'locked';
  }

  reasonFor(id: string): string | null {
    return this.access().get(id)?.reason ?? null;
  }
}
