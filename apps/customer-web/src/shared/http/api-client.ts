import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app-config';

export type QueryParams = Record<string, string | number | boolean | null | undefined>;

/**
 * Thin wrapper around HttpClient that applies the configured API base URL.
 * Module clients use this so a module can later point at its own service by
 * changing only its base path.
 */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = APP_CONFIG.apiBaseUrl.replace(/\/$/, '');

  get<T>(path: string, params?: QueryParams): Observable<T> {
    return this.http.get<T>(this.buildUrl(path), { params: toHttpParams(params) });
  }

  put<T>(path: string, body: unknown, params?: QueryParams): Observable<T> {
    return this.http.put<T>(this.buildUrl(path), body, { params: toHttpParams(params) });
  }
  post<T>(path: string, body: unknown, params?: QueryParams): Observable<T> {
    return this.http.post<T>(this.buildUrl(path), body, { params: toHttpParams(params) });
  }

  patch<T>(path: string, body: unknown, params?: QueryParams): Observable<T> {
    return this.http.patch<T>(this.buildUrl(path), body, { params: toHttpParams(params) });
  }

  delete<T>(path: string, params?: QueryParams): Observable<T> {
    return this.http.delete<T>(this.buildUrl(path), { params: toHttpParams(params) });
  }

  getBlob(path: string, params?: QueryParams): Observable<HttpResponse<Blob>> {
    return this.http.get(this.buildUrl(path), {
      params: toHttpParams(params),
      observe: 'response',
      responseType: 'blob',
    });
  }

  private buildUrl(path: string): string {
    const suffix = path.startsWith('/') ? path : `/${path}`;
    return `${this.baseUrl}${suffix}`;
  }
}

function toHttpParams(params?: QueryParams): HttpParams {
  let httpParams = new HttpParams();

  if (!params) {
    return httpParams;
  }

  for (const [key, value] of Object.entries(params)) {
    if (value !== null && value !== undefined) {
      httpParams = httpParams.set(key, String(value));
    }
  }

  return httpParams;
}
