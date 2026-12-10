import { Injectable, computed, signal } from '@angular/core';

export interface AuthUser {
  id: string;
  fullName: string;
  role: string;
  audience: string;
}

const DEMO_USER: AuthUser = {
  id: 'demo-user-1',
  fullName: 'Jordan Avery',
  role: 'customer',
  audience: 'customer',
};

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly _user = signal<AuthUser | null>(DEMO_USER);

  readonly user = this._user.asReadonly();

  readonly isAuthenticated = computed(() => this._user() !== null);

  readonly firstName = computed(() => {
    const user = this._user();
    if (!user) {
      return 'Trader';
    }

    const [first] = user.fullName.trim().split(/\s+/);
    return first || 'Trader';
  });

  readonly headers = computed<Record<string, string>>(() => {
    const user = this._user();
    const headers: Record<string, string> = {};

    if (user) {
      headers['X-User-Id'] = user.id;
      headers['X-User-Name'] = user.fullName;
      headers['X-User-Role'] = user.role;
      headers['X-User-Audience'] = user.audience;
    }

    return headers;
  });

  logout(): void {
    this._user.set(null);
  }
}
