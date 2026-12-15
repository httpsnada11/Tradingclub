import { Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { tap } from 'rxjs';

export interface AuthUser {
  id: string;
  fullName: string;
  email: string;
  role: string;
}

export interface AuthResponse {
  token: string;
  user: AuthUser;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly apiBase = '/api/v1/auth';
  private readonly storageKey = 'xmarkets_user';
  private readonly tokenKey = 'xmarkets_token';

  readonly currentUser = signal<AuthUser | null>(this.loadStoredUser());
  readonly user = this.currentUser;

  constructor(private http: HttpClient, private router: Router) {}

  private loadStoredUser(): AuthUser | null {
    try {
      const raw = localStorage.getItem(this.storageKey);
      return raw ? (JSON.parse(raw) as AuthUser) : null;
    } catch {
      return null;
    }
  }

  token(): string | null {
    return localStorage.getItem(this.tokenKey);
  }

  isLoggedIn(): boolean {
    return !!this.token() && this.currentUser() !== null;
  }

  private persist(res: AuthResponse) {
    localStorage.setItem(this.storageKey, JSON.stringify(res.user));
    localStorage.setItem(this.tokenKey, res.token);
    this.currentUser.set(res.user);
  }

  register(payload: {
    fullName: string;
    email: string;
    country?: string;
    phoneNumber?: string;
    password: string;
  }) {
    return this.http.post<AuthResponse>(`${this.apiBase}/register`, payload).pipe(tap((res) => this.persist(res)));
  }

  login(payload: { email: string; password: string; keepSignedIn: boolean }) {
    return this.http.post<AuthResponse>(`${this.apiBase}/login`, payload).pipe(tap((res) => this.persist(res)));
  }

  logout() {
    this.http.post(`${this.apiBase}/logout`, {}).subscribe({ error: () => {} });
    localStorage.removeItem(this.storageKey);
    localStorage.removeItem(this.tokenKey);
    this.currentUser.set(null);
    this.router.navigate(['/login']);
  }
}
