import { HttpErrorResponse } from '@angular/common/http';
import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { NEVER, Observable, of, throwError } from 'rxjs';
import { ApiClient } from '../../../shared/http/api-client';
import { SocialTradingAuthFacade, SocialTradingAuthResult } from './social-trading-auth.facade';

function httpError(status: number, body: unknown): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: body });
}

describe('SocialTradingAuthFacade', () => {
  let get: jasmine.Spy;
  let facade: SocialTradingAuthFacade;

  beforeEach(() => {
    get = jasmine.createSpy('get');
    TestBed.configureTestingModule({
      providers: [
        SocialTradingAuthFacade,
        { provide: ApiClient, useValue: { get } as unknown as ApiClient },
      ],
    });
    facade = TestBed.inject(SocialTradingAuthFacade);
  });

  function collect(accountId?: string): SocialTradingAuthResult[] {
    const results: SocialTradingAuthResult[] = [];
    facade.fetchAuthUrl(accountId).subscribe((result) => results.push(result));
    return results;
  }

  it('maps a successful response to the token URL', () => {
    get.and.returnValue(of({ url: 'https://copy.mymaamarkets.com/external/copy-trading/sso?token=abc' }));

    expect(collect()).toEqual([
      { kind: 'success', url: 'https://copy.mymaamarkets.com/external/copy-trading/sso?token=abc' },
    ]);
    expect(get).toHaveBeenCalledWith('social-trading/auth-url', { accountId: undefined });
  });

  it('passes an explicit accountId through as a query param', () => {
    get.and.returnValue(of({ url: 'https://copy.mymaamarkets.com/t' }));
    collect('11111111-1111-1111-1111-111111111111');

    expect(get).toHaveBeenCalledWith('social-trading/auth-url', {
      accountId: '11111111-1111-1111-1111-111111111111',
    });
  });

  it('maps NO_LINKED_MT_ACCOUNT to a typed no-linked-account result', () => {
    get.and.returnValue(throwError(() => httpError(404, { error_code: 'NO_LINKED_MT_ACCOUNT' })));

    expect(collect()).toEqual([{ kind: 'no-linked-account' }]);
  });

  it('maps every other failure to unavailable without throwing', () => {
    const failures: unknown[] = [
      httpError(503, { error_code: 'SSO_NOT_CONFIGURED' }),
      httpError(502, { error_code: 'B2COPY_UPSTREAM_ERROR' }),
      httpError(504, { error_code: 'B2COPY_TIMEOUT' }),
      httpError(404, { error_code: 'ACCOUNT_NOT_FOUND' }),
      httpError(429, { error_code: 'RATE_LIMITED' }),
      httpError(401, null),
      httpError(0, null),
      new Error('network down'),
    ];

    for (const failure of failures) {
      get.and.returnValue(throwError(() => failure));
      expect(collect()).toEqual([{ kind: 'unavailable' }]);
    }
  });

  it('treats an empty url as unavailable', () => {
    get.and.returnValue(of({}));
    expect(collect()).toEqual([{ kind: 'unavailable' }]);
  });

  it('times out slow requests as unavailable', fakeAsync(() => {
    get.and.returnValue(NEVER as Observable<never>);
    const results = collect();

    tick(7999);
    expect(results).toEqual([]);
    tick(1);
    expect(results).toEqual([{ kind: 'unavailable' }]);
  }));
});
