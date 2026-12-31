import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of, timeout } from 'rxjs';
import { ApiClient } from '../../../shared/http/api-client';

export type SocialTradingAuthResult =
  | { kind: 'success'; url: string }
  | { kind: 'no-linked-account' }
  | { kind: 'unavailable' };

interface SocialTradingAuthUrlDto {
  url?: string | null;
  error_code?: string | null;
}

const AUTH_REQUEST_TIMEOUT_MS = 8000;
const NO_LINKED_ACCOUNT_CODE = 'NO_LINKED_MT_ACCOUNT';

@Injectable({ providedIn: 'root' })
export class SocialTradingAuthFacade {
  private readonly api = inject(ApiClient);

  /**
   * Requests a fresh B2COPY SSO URL. Never throws: failures are folded into a
   * typed result so templates only render states, never raw error codes.
   */
  fetchAuthUrl(accountId?: string): Observable<SocialTradingAuthResult> {
    return this.api.get<SocialTradingAuthUrlDto>('social-trading/auth-url', { accountId }).pipe(
      timeout(AUTH_REQUEST_TIMEOUT_MS),
      map((response) =>
        response?.url
          ? { kind: 'success' as const, url: response.url }
          : { kind: 'unavailable' as const },
      ),
      catchError((error: unknown) => of(toFailure(error))),
    );
  }
}

function toFailure(error: unknown): SocialTradingAuthResult {
  if (error instanceof HttpErrorResponse) {
    const body: unknown = error.error;
    if (body && typeof body === 'object' && (body as SocialTradingAuthUrlDto).error_code === NO_LINKED_ACCOUNT_CODE) {
      return { kind: 'no-linked-account' };
    }
  }
  return { kind: 'unavailable' };
}
