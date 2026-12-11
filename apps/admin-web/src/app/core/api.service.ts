import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly base = '/api';
  constructor(private http: HttpClient) {}

  getOverview(): Observable<any> {
    return this.http.get(`${this.base}/admin/overview`);
  }
}
