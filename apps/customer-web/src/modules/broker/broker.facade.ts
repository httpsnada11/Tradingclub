import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { BrokerApiClient } from './api/broker-api.client';
import {
  BrokerConnectionDto,
  CreateBrokerConnectionRequest,
  RotateBrokerKeyRequest,
} from './types/broker.types';

@Injectable({ providedIn: 'root' })
export class BrokerFacade {
  private readonly api = inject(BrokerApiClient);

  readonly connections = signal<BrokerConnectionDto[]>([]);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly success = signal<string | null>(null);

  clearMessages(): void {
    this.error.set(null);
    this.success.set(null);
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const items = await firstValueFrom(this.api.list());
      this.connections.set(items);
    } catch (err) {
      this.error.set(parseBrokerError(err));
    } finally {
      this.loading.set(false);
    }
  }

  async create(request: CreateBrokerConnectionRequest): Promise<boolean> {
    this.saving.set(true);
    this.clearMessages();
    try {
      const created = await firstValueFrom(this.api.create(request));
      this.connections.update((list) => [created, ...list]);
      this.success.set('Broker account connected successfully.');
      return true;
    } catch (err) {
      this.error.set(parseBrokerError(err));
      return false;
    } finally {
      this.saving.set(false);
    }
  }

  async rotateKey(id: string, request: RotateBrokerKeyRequest): Promise<boolean> {
    this.saving.set(true);
    this.clearMessages();
    try {
      const updated = await firstValueFrom(this.api.rotateKey(id, request));
      this.connections.update((list) => list.map((c) => (c.id === id ? updated : c)));
      this.success.set('Credential key rotated.');
      return true;
    } catch (err) {
      this.error.set(parseBrokerError(err));
      return false;
    } finally {
      this.saving.set(false);
    }
  }

  async disconnect(id: string): Promise<boolean> {
    this.saving.set(true);
    this.clearMessages();
    try {
      const updated = await firstValueFrom(this.api.disconnect(id));
      this.connections.update((list) => list.map((c) => (c.id === id ? updated : c)));
      this.success.set('Broker account disconnected. Past trades are preserved.');
      return true;
    } catch (err) {
      this.error.set(parseBrokerError(err));
      return false;
    } finally {
      this.saving.set(false);
    }
  }

  async delete(id: string): Promise<boolean> {
    this.saving.set(true);
    this.clearMessages();
    try {
      await firstValueFrom(this.api.delete(id));
      this.connections.update((list) => list.filter((c) => c.id !== id));
      this.success.set('Broker connection removed.');
      return true;
    } catch (err) {
      this.error.set(parseBrokerError(err));
      return false;
    } finally {
      this.saving.set(false);
    }
  }
}

export function parseBrokerError(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    const body = err.error as { detail?: string; title?: string; error?: string } | string | null;
    if (body && typeof body === 'object') {
      return body.detail || body.error || body.title || `Request failed (${err.status}).`;
    }
    if (typeof body === 'string' && body.trim().length > 0) {
      return body.trim();
    }
    if (err.status === 0) {
      return 'Unable to reach the server. Please try again.';
    }
    return `Request failed (${err.status}).`;
  }
  return err instanceof Error && err.message ? err.message : 'An unexpected error occurred.';
}
