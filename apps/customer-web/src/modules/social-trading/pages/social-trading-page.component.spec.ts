import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { APP_CONFIG, APP_CONFIG_TOKEN, AppConfig } from '../../../shared/config/app-config';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { Mt5AccountDto } from '../../../shared/mt5/mt5-api.client';
import { Mt5StateService } from '../../../shared/mt5/mt5-state.service';
import { ThemeName, ThemeService } from '../../../shared/theme/theme.service';
import { socialTradingTranslations } from '../i18n/social-trading.translations';
import {
  SocialTradingAuthFacade,
  SocialTradingAuthResult,
} from '../services/social-trading-auth.facade';
import { SocialTradingPageComponent } from './social-trading-page.component';

const TOKEN_URL = 'https://copy.mymaamarkets.com/external/copy-trading/sso?token=abc';

class TestThemeService {
  private readonly current = signal<ThemeName>('tokyo-night');
  readonly theme = this.current.asReadonly();
  setTheme(theme: ThemeName): void {
    this.current.set(theme);
  }
}

class AuthStub {
  readonly calls: Subject<SocialTradingAuthResult>[] = [];
  readonly fetchAuthUrl = jasmine.createSpy('fetchAuthUrl').and.callFake(() => {
    const call = new Subject<SocialTradingAuthResult>();
    this.calls.push(call);
    return call.asObservable();
  });

  respond(result: SocialTradingAuthResult, callIndex = this.calls.length - 1): void {
    this.calls[callIndex].next(result);
    this.calls[callIndex].complete();
  }
}

class Mt5Stub {
  private readonly _accounts = signal<Mt5AccountDto[]>([]);
  private readonly _loading = signal(false);
  readonly accounts = this._accounts.asReadonly();
  readonly loading = this._loading.asReadonly();
  readonly refreshAccounts = jasmine.createSpy('refreshAccounts');

  setAccounts(accounts: Partial<Mt5AccountDto>[]): void {
    this._accounts.set(accounts as Mt5AccountDto[]);
  }
}

function configWith(
  overrides: {
    embedUrl?: string;
    allowedHosts?: readonly string[];
    ssoAllowedHosts?: readonly string[];
    supportsLightTheme?: boolean;
  } = {},
): AppConfig {
  return {
    ...APP_CONFIG,
    footerLinks: [...APP_CONFIG.footerLinks],
    socialTrading: {
      embedUrl:
        overrides.embedUrl ?? 'https://copy.mymaamarkets.com/external/copy-trading/leaderboard',
      allowedHosts: overrides.allowedHosts ?? ['copy.mymaamarkets.com'],
      ssoAllowedHosts: overrides.ssoAllowedHosts ?? ['copy.mymaamarkets.com'],
    },
    featureFlags: {
      ...APP_CONFIG.featureFlags,
      'SocialTrading:SupportsLightTheme': overrides.supportsLightTheme ?? true,
    },
  };
}

describe('SocialTradingPageComponent', () => {
  let fixture: ComponentFixture<SocialTradingPageComponent>;
  let theme: TestThemeService;
  let auth: AuthStub;
  let mt5: Mt5Stub;

  async function setup(
    overrides: Parameters<typeof configWith>[0] = {},
    resolveWith: SocialTradingAuthResult | null = { kind: 'unavailable' },
  ): Promise<void> {
    theme = new TestThemeService();
    auth = new AuthStub();
    mt5 = new Mt5Stub();
    await TestBed.configureTestingModule({
      imports: [SocialTradingPageComponent],
      providers: [
        I18nService,
        provideRouter([]),
        { provide: ThemeService, useValue: theme },
        { provide: APP_CONFIG_TOKEN, useValue: configWith(overrides) },
        { provide: SocialTradingAuthFacade, useValue: auth },
        { provide: Mt5StateService, useValue: mt5 },
      ],
    }).compileComponents();

    TestBed.inject(I18nService).register(socialTradingTranslations);
    jasmine.clock().install();
    fixture = TestBed.createComponent(SocialTradingPageComponent);
    fixture.detectChanges();
    if (resolveWith) {
      auth.respond(resolveWith);
      fixture.detectChanges();
    }
  }

  function frame(): HTMLIFrameElement | null {
    return fixture.nativeElement.querySelector('iframe');
  }

  function notice(): HTMLElement | null {
    return fixture.nativeElement.querySelector('.social-notice');
  }

  afterEach(() => jasmine.clock().uninstall());

  it('renders the standard heading and the iframe with exact attributes and no new-tab link', async () => {
    await setup();
    mt5.setAccounts([{ accountLogin: 77632289 }]);
    fixture.detectChanges();
    const target = (fixture.componentInstance as any).embed();
    const iframe = frame();
    expect(iframe).not.toBeNull();
    expect(iframe?.src).toBe(target.url);
    expect(fixture.nativeElement.querySelector('h1.social-title')?.textContent).toContain('Social Trading');
    expect(fixture.nativeElement.querySelector('a')).toBeNull();
    expect(iframe?.getAttribute('title')).toBe('Social Trading');
    expect(iframe?.getAttribute('sandbox')).toBe(
      'allow-scripts allow-same-origin allow-forms allow-popups allow-modals allow-popups-to-escape-sandbox',
    );
    expect(iframe?.getAttribute('allow')).toBeNull();
    expect(iframe?.getAttribute('referrerpolicy')).toBe('strict-origin-when-cross-origin');
    expect(iframe?.hasAttribute('allowfullscreen')).toBeTrue();
  });

  it('shows not-configured state and no iframe when the embed URL is empty', async () => {
    await setup({ embedUrl: '' });
    expect(frame()).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Social trading is not configured.');
  });

  it('shows timeout fallback with Retry and recreates iframe after a fresh auth response', async () => {
    await setup();
    const original = frame();
    jasmine.clock().tick(15_000);
    fixture.detectChanges();
    const fallback = fixture.nativeElement.querySelector('.embed-fallback');
    expect(fallback?.textContent).toContain('Social trading could not load inside the app');
    expect(fixture.nativeElement.querySelector('[aria-live="polite"]')?.textContent).toContain(
      'Social trading could not load inside the app',
    );
    const retry: HTMLButtonElement | null = fixture.nativeElement.querySelector('.embed-fallback button');
    expect(retry).not.toBeNull();
    retry!.click();
    fixture.detectChanges();
    expect(auth.fetchAuthUrl).toHaveBeenCalledTimes(2);
    auth.respond({ kind: 'unavailable' });
    fixture.detectChanges();
    expect(frame()).not.toBe(original);
    expect(fixture.nativeElement.querySelector('.embed-fallback')).toBeNull();
  });

  it('reloads iframe on theme change when light supported (debounced)', async () => {
    await setup({ supportsLightTheme: true });
    const original = frame();
    expect(original?.src).toContain('theme=dark');
    theme.setTheme('tokyo-night-light');
    fixture.detectChanges();
    jasmine.clock().tick(199);
    fixture.detectChanges();
    expect(frame()).toBe(original);
    jasmine.clock().tick(1);
    fixture.detectChanges();
    expect(frame()).not.toBe(original);
    expect(frame()?.src).toContain('theme=light');
    expect(auth.fetchAuthUrl).toHaveBeenCalledTimes(2);
  });

  it('does not refetch on theme change when the embed does not support light theme', async () => {
    await setup({ supportsLightTheme: false });
    theme.setTheme('tokyo-night-light');
    fixture.detectChanges();
    jasmine.clock().tick(200);
    fixture.detectChanges();
    expect(auth.fetchAuthUrl).toHaveBeenCalledTimes(1);
  });

  it('adds no third-party script elements to the document', async () => {
    const before = Array.from(document.querySelectorAll('script')).map((s) => s.src);
    await setup();
    const after = Array.from(document.querySelectorAll('script')).map((s) => s.src);
    expect(after).toEqual(before);
  });

  it('keeps the iframe unset while the auth request is in flight', async () => {
    await setup({}, null);
    expect(frame()).toBeNull();

    auth.respond({ kind: 'unavailable' });
    fixture.detectChanges();
    expect(frame()).not.toBeNull();
  });

  it('embeds the SSO token URL verbatim when its host is allowed', async () => {
    await setup({}, { kind: 'success', url: TOKEN_URL });
    expect(frame()?.src).toBe(TOKEN_URL);
    expect(notice()).toBeNull();
  });

  it('falls back to the public leaderboard when the SSO URL host is not allowed', async () => {
    await setup({}, { kind: 'success', url: 'https://evil.example/sso?token=abc' });
    expect(frame()?.src).toContain('https://copy.mymaamarkets.com/external/copy-trading/leaderboard');
  });

  it('shows the connect-MT5 notice when the backend reports no linked account', async () => {
    await setup({}, { kind: 'no-linked-account' });
    const banner = notice();
    expect(banner).not.toBeNull();
    expect(banner?.textContent).toContain('Connect your MT5 account');
    const link = banner?.querySelector('a');
    expect(link?.getAttribute('href')).toBe('/connect-mt5');
    expect(link?.textContent).toContain('Connect MT5');
  });

  it('shows the notice when SSO is inactive and MT5 has no account with a login', async () => {
    await setup();
    mt5.setAccounts([{ accountLogin: null }]);
    fixture.detectChanges();
    expect(notice()).not.toBeNull();
  });

  it('hides the notice when an MT5 account with a login exists', async () => {
    await setup();
    mt5.setAccounts([{ accountLogin: 77632289 }]);
    fixture.detectChanges();
    expect(notice()).toBeNull();
  });

  it('hides the notice when SSO is active even without an MT5 account', async () => {
    await setup({}, { kind: 'success', url: TOKEN_URL });
    expect(notice()).toBeNull();
  });

  it('applies only the latest auth response when responses arrive out of order', async () => {
    await setup({}, null);
    (fixture.componentInstance as any).onRetryRequested();
    fixture.detectChanges();
    expect(auth.calls.length).toBe(2);

    auth.respond({ kind: 'success', url: 'https://copy.mymaamarkets.com/second' }, 1);
    auth.respond({ kind: 'success', url: 'https://copy.mymaamarkets.com/first' }, 0);
    fixture.detectChanges();

    expect(frame()?.src).toBe('https://copy.mymaamarkets.com/second');
  });

  it('never stores or logs the SSO URL', async () => {
    spyOn(localStorage, 'setItem').and.callThrough();
    spyOn(sessionStorage, 'setItem').and.callThrough();
    spyOn(console, 'log').and.callThrough();
    await setup({}, { kind: 'success', url: TOKEN_URL });

    const stored = [...(localStorage.setItem as jasmine.Spy).calls.allArgs(), ...(sessionStorage.setItem as jasmine.Spy).calls.allArgs()];
    expect(stored.some((args) => args.some((value) => String(value).includes('token=abc')))).toBeFalse();
    expect((console.log as jasmine.Spy).calls.allArgs().some((args) => args.some((value) => String(value).includes('token=abc')))).toBeFalse();
  });
});
