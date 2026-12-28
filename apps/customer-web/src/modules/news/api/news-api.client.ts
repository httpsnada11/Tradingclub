import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { NewsCategoryDto, NewsFeedResponse, NewsNewCountResponse } from '../types/news.types';

@Injectable({ providedIn: 'root' })
export class NewsApiClient {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/news';

  getItems(opts: { category?: string; q?: string; cursor?: string; limit?: number; lang?: string }): Observable<NewsFeedResponse> {
    let params = new HttpParams();
    if (opts.category) params = params.set('category', opts.category);
    if (opts.q) params = params.set('q', opts.q);
    if (opts.cursor) params = params.set('cursor', opts.cursor);
    if (opts.limit) params = params.set('limit', String(opts.limit));
    if (opts.lang) params = params.set('lang', opts.lang);
    return this.http.get<NewsFeedResponse>(`${this.base}/items`, { params });
  }

  getCategories(): Observable<NewsCategoryDto[]> {
    return this.http.get<NewsCategoryDto[]>(`${this.base}/categories`);
  }

  getNewCount(since: string): Observable<NewsNewCountResponse> {
    const params = new HttpParams().set('since', since);
    return this.http.get<NewsNewCountResponse>(`${this.base}/new-count`, { params });
  }

  getSaved(opts: { cursor?: string; limit?: number; lang?: string; q?: string }): Observable<NewsFeedResponse> {
    let params = new HttpParams();
    if (opts.cursor) params = params.set('cursor', opts.cursor);
    if (opts.limit) params = params.set('limit', String(opts.limit));
    if (opts.lang) params = params.set('lang', opts.lang);
    if (opts.q) params = params.set('q', opts.q);
    return this.http.get<NewsFeedResponse>(`${this.base}/saved`, { params });
  }

  save(id: string): Observable<void> {
    return this.http.put<void>(`${this.base}/saved/${encodeURIComponent(id)}`, {});
  }

  unsave(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/saved/${encodeURIComponent(id)}`);
  }
}
