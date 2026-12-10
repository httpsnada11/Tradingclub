import { Injectable } from '@angular/core';
import { Observable, Subject, filter, map } from 'rxjs';

export interface DomainEvent<T = unknown> {
  topic: string;
  payload: T;
  occurredAt: Date;
}

/**
 * In-process frontend event bus. Mirrors the backend IEventBus so modules can
 * talk without importing each other's internals; swap for a socket/broker
 * client later without changing publishers.
 */
@Injectable({ providedIn: 'root' })
export class EventBus {
  private readonly bus = new Subject<DomainEvent>();

  publish<T>(topic: string, payload: T): void {
    this.bus.next({ topic, payload, occurredAt: new Date() });
  }

  on<T>(topic: string): Observable<T> {
    return this.bus.pipe(
      filter((event) => event.topic === topic),
      map((event) => event.payload as T),
    );
  }
}
