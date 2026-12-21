import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { APP_CONFIG, APP_CONFIG_TOKEN, AppConfig } from '../../../shared/config/app-config';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { ThemeName, ThemeService } from '../../../shared/theme/theme.service';
import { tradingCalculatorTranslations } from '../i18n/trading-calculator.translations';
import { TradingCalculatorPageComponent } from './trading-calculator-page.component';

class TestThemeService {
  private readonly current = signal<ThemeName>('tokyo-night');
  readonly theme = this.current.asReadonly();

  setTheme(theme: ThemeName): void {
    this.current.set(theme);
  }
}

function configWith(overrides: {
  embedUrl?: string;
  allowedHosts?: readonly string[];
  supportsDarkTheme?: boolean;
} = {}): AppConfig {
  return {
    ...APP_CONFIG,
    footerLinks: [...APP_CONFIG.footerLinks],
    calculator: {
      embedUrl: overrides.embedUrl ?? 'https://calc.tradequo.invalid',
      allowedHosts: overrides.allowedHosts ?? ['calc.tradequo.invalid'],
    },
    featureFlags: {
      ...APP_CONFIG.featureFlags,
      'Calculator:SupportsDarkTheme': overrides.supportsDarkTheme ?? false,
    },
  };
}

describe('TradingCalculatorPageComponent', () => {
  let fixture: ComponentFixture<TradingCalculatorPageComponent>;
  let component: any;
  let theme: TestThemeService;
  let realOnFrameLoad: () => void;

  async function setup(overrides: { embedUrl?: string; supportsDarkTheme?: boolean } = {}): Promise<void> {
    theme = new TestThemeService();
    await TestBed.configureTestingModule({
      imports: [TradingCalculatorPageComponent],
      providers: [
        I18nService,
        { provide: ThemeService, useValue: theme },
        { provide: APP_CONFIG_TOKEN, useValue: configWith(overrides) },
      ],
    }).compileComponents();

    TestBed.inject(I18nService).register(tradingCalculatorTranslations);
    jasmine.clock().install();
    fixture = TestBed.createComponent(TradingCalculatorPageComponent);
    component = fixture.componentInstance as any;
    realOnFrameLoad = component.onFrameLoad.bind(component);
    spyOn(component, 'onFrameLoad');
    fixture.detectChanges();
  }

  function frame(): HTMLIFrameElement | null {
    return fixture.nativeElement.querySelector('iframe');
  }

  function link(): HTMLAnchorElement | null {
    return fixture.nativeElement.querySelector('.calculator-help a');
  }

  afterEach(() => {
    jasmine.clock().uninstall();
  });

  it('uses the same validated URL for the iframe and new-tab link with exact attributes', async () => {
    await setup({ supportsDarkTheme: true });
    const target = (fixture.componentInstance as any).embed();
    const iframe = frame();
    const anchor = link();

    expect(iframe).not.toBeNull();
    expect(iframe?.src).toBe(target.url);
    expect(link()?.getAttribute('href')).toBe(target.url);
    expect(anchor?.target).toBe('_blank');
    expect(anchor?.rel).toBe('noopener noreferrer');
    expect(iframe?.getAttribute('title')).toBe('Trading Calculator');
    expect(iframe?.getAttribute('sandbox')).toBe('allow-scripts allow-same-origin allow-forms allow-popups');
    expect(iframe?.getAttribute('allow')).toBe('clipboard-write; fullscreen');
    expect(iframe?.getAttribute('referrerpolicy')).toBe('strict-origin-when-cross-origin');
    expect(iframe?.hasAttribute('allowfullscreen')).toBeFalse();
    expect(iframe?.hasAttribute('postMessage')).toBeFalse();
  });

  it('keeps the loaded iframe visible with no skeleton or fallback, even after 20s', async () => {
    await setup();

    expect(fixture.nativeElement.querySelector('.calculator-skeleton')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.calculator-card').getAttribute('aria-busy')).toBe('true');

    component.onFrameLoad.and.callFake(realOnFrameLoad);
    frame()?.dispatchEvent(new Event('load'));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.calculator-skeleton')).toBeNull();
    expect(fixture.nativeElement.querySelector('.calculator-fallback')).toBeNull();
    expect(fixture.nativeElement.querySelector('.calculator-card').getAttribute('aria-busy')).toBe('false');
    expect(frame()?.classList.contains('calculator-frame--blocked')).toBeFalse();

    jasmine.clock().tick(20_000);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.calculator-skeleton')).toBeNull();
    expect(fixture.nativeElement.querySelector('.calculator-fallback')).toBeNull();
    expect(fixture.nativeElement.querySelector('.calculator-card').getAttribute('aria-busy')).toBe('false');
    expect(frame()?.classList.contains('calculator-frame--blocked')).toBeFalse();
  });

  it('shows an announced fallback if the iframe never loads and Retry recreates the iframe', async () => {
    await setup();
    const originalFrame = frame();

    jasmine.clock().tick(7_999);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.calculator-fallback')).toBeNull();

    jasmine.clock().tick(1);
    fixture.detectChanges();

    const fallback = fixture.nativeElement.querySelector('.calculator-fallback');
    expect(fallback?.textContent).toContain('The calculator could not load inside the app');
    expect(fallback?.textContent).toContain('Open it in a new tab to use TradeQuo directly.');
    expect(fixture.nativeElement.querySelector('[aria-live="polite"]').textContent).toContain(
      'The calculator could not load inside the app',
    );
    expect(fixture.nativeElement.querySelector('.calculator-skeleton')).toBeNull();
    expect(fixture.nativeElement.querySelector('.calculator-card').getAttribute('aria-busy')).toBe('false');

    const retry: HTMLButtonElement = fixture.nativeElement.querySelector('.calculator-button--secondary');
    retry.click();
    fixture.detectChanges();

    expect(frame()).not.toBe(originalFrame);
    expect(fixture.nativeElement.querySelector('.calculator-fallback')).toBeNull();
    expect(fixture.nativeElement.querySelector('.calculator-skeleton')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.calculator-card').getAttribute('aria-busy')).toBe('true');
    expect(frame()?.classList.contains('calculator-frame--blocked')).toBeFalse();

    jasmine.clock().tick(8_000);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.calculator-fallback')).not.toBeNull();
  });

  it('reloads the iframe with a debounced theme change when dark is supported', async () => {
    await setup({ supportsDarkTheme: true });
    const originalFrame = frame();
    expect(originalFrame?.src).toContain('theme=dark');

    theme.setTheme('tokyo-night-light');
    fixture.detectChanges();

    jasmine.clock().tick(100);
    fixture.detectChanges();
    expect(frame()).toBe(originalFrame);
    expect(frame()?.src).toContain('theme=dark');

    jasmine.clock().tick(100);
    fixture.detectChanges();

    expect(frame()).not.toBe(originalFrame);
    expect(frame()?.src).toContain('theme=light');
  });

  it('coalesces rapid theme changes that return to the applied theme', async () => {
    await setup({ supportsDarkTheme: true });
    const originalFrame = frame();

    theme.setTheme('tokyo-night-light');
    fixture.detectChanges();
    theme.setTheme('tokyo-night');
    fixture.detectChanges();

    jasmine.clock().tick(200);
    fixture.detectChanges();

    expect(frame()).toBe(originalFrame);
  });

  it('shows an error state when the configured URL is invalid', async () => {
    await setup({ embedUrl: '' });

    expect(frame()).toBeNull();
    expect(link()).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('The calculator is not available right now.');
  });
});
