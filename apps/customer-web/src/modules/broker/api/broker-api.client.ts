import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../../../shared/config/app-config';
import {
  BrokerConnectionDto,
  CreateBrokerConnectionRequest,
  RotateBrokerKeyRequest,
} from '../types/broker.types';

@Injectable({ providedIn: 'root' })
export class BrokerApiClient {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${APP_CONFIG.apiBaseUrl.replace(/\/$/, '')}/brokers/connections`;

  list(): Observable<BrokerConnectionDto[]> {
    return this.http.get<BrokerConnectionDto[]>(this.baseUrl);
  }

  get(id: string): Observable<BrokerConnectionDto> {
    return this.http.get<BrokerConnectionDto>(`${this.baseUrl}/${id}`);
  }

  create(request: CreateBrokerConnectionRequest): Observable<BrokerConnectionDto> {
    return this.http.post<BrokerConnectionDto>(this.baseUrl, request);
  }

  rotateKey(id: string, request: RotateBrokerKeyRequest): Observable<BrokerConnectionDto> {
    return this.http.post<BrokerConnectionDto>(`${this.baseUrl}/${id}/rotate-key`, request);
  }

  disconnect(id: string): Observable<BrokerConnectionDto> {
    return this.http.post<BrokerConnectionDto>(`${this.baseUrl}/${id}/disconnect`, null);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }
}
