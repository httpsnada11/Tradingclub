import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { APP_CONFIG, APP_CONFIG_TOKEN, AppConfig } from '../../../shared/config/app-config';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { ThemeName, ThemeService } from '../../../shared/theme/theme.service';
import { socialTradingTranslations } from '../i18n/social-trading.translations';
import { SocialTradingPageComponent } from './social-trading-page.component';

class TestThemeService {
  private readonly current = signal<ThemeName>('tokyo-night');
  readonly theme = this.current.asReadonly();
  setTheme(theme: ThemeName): void { this.current.set(theme); }
}

function configWith(overrides: { embedUrl?: string; allowedHosts?: readonly string[]; supportsLightTheme?: boolean } = {}): AppConfig {
  return {
    ...APP_CONFIG,
    footerLinks: [...APP_CONFIG.footerLinks],
    socialTrading: {
      embedUrl: overrides.embedUrl ?? 'https://copy.mymaamarkets.com/external/copy-trading/leaderboard',
      allowedHosts: overrides.allowedHosts ?? ['copy.mymaamarkets.com'],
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

  async function setup(overrides: Parameters<typeof configWith>[0] = {}): Promise<void> {
    theme = new TestThemeService();
    await TestBed.configureTestingModule({
      imports: [SocialTradingPageComponent],
      providers: [
        I18nService,
        { provide: ThemeService, useValue: theme },
        { provide: APP_CONFIG_TOKEN, useValue: configWith(overrides) },
      ],
    }).compileComponents();

    TestBed.inject(I18nService).register(socialTradingTranslations);
    jasmine.clock().install();
    fixture = TestBed.createComponent(SocialTradingPageComponent);
    fixture.detectChanges();
  }

  function frame(): HTMLIFrameElement | null {
    return fixture.nativeElement.querySelector('iframe');
  }

  afterEach(() => jasmine.clock().uninstall());

  it('renders the standard heading and the iframe with exact attributes and no new-tab link', async () => {
    await setup();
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

  it('shows timeout fallback with Retry and recreates iframe', async () => {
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
  });

  it('adds no third-party script elements to the document', async () => {
    const before = Array.from(document.querySelectorAll('script')).map((s) => s.src);
    await setup();
    const after = Array.from(document.querySelectorAll('script')).map((s) => s.src);
    expect(after).toEqual(before);
  });
});


