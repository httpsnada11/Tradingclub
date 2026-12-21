import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnDestroy,
  OnInit,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { SkeletonComponent } from '../../../shared/ui/skeleton/skeleton.component';
import { ThemeName, ThemeService } from '../../../shared/theme/theme.service';
import { TradingCalculatorEmbedService } from '../services/trading-calculator-embed.service';

const FRAME_LOAD_TIMEOUT_MS = 8_000;
const PROVIDER_READY_TIMEOUT_MS = 6_000;
const THEME_DEBOUNCE_MS = 200;

@Component({
  selector: 'app-trading-calculator-page',
  standalone: true,
  imports: [CommonModule, SkeletonComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './trading-calculator-page.component.html',
  styleUrl: './trading-calculator-page.component.css',
})
export class TradingCalculatorPageComponent implements OnInit, OnDestroy {
  private readonly themeService = inject(ThemeService);
  private readonly i18nService = inject(I18nService);
  private readonly embedService = inject(TradingCalculatorEmbedService);
  private readonly destroyRef = inject(DestroyRef);

  private loadTimer?: ReturnType<typeof setTimeout>;
  private themeTimer?: ReturnType<typeof setTimeout>;
  private observedTheme: ThemeName | null = null;
  private providerTimerStarted = false;

  private readonly appliedTheme = signal<ThemeName>(this.themeService.theme());
  protected readonly frames = signal<number[]>([0]);
  private readonly timedOut = signal(false);

  protected readonly embed = computed(() =>
    this.embedService.build(this.appliedTheme(), this.i18nService.language()),
  );
  protected readonly isLoading = computed(() => !this.timedOut() && this.embed() !== null);
  protected readonly showTimeout = computed(() => this.timedOut() && this.embed() !== null);
  protected readonly frameGeneration = computed(() => this.frames()[0] ?? 0);

  constructor() {
    this.observedTheme = this.themeService.theme();

    effect(() => {
      const nextTheme = this.themeService.theme();
      if (nextTheme === this.observedTheme) return;

      this.observedTheme = nextTheme;
      if (!this.embedService.darkThemeSupported) return;

      if (this.themeTimer) clearTimeout(this.themeTimer);
      this.themeTimer = setTimeout(() => {
        if (nextTheme !== this.themeService.theme()) return;
        if (nextTheme === this.appliedTheme()) return;
        this.appliedTheme.set(nextTheme);
        this.recreateFrame();
      }, THEME_DEBOUNCE_MS);
    });

    this.destroyRef.onDestroy(() => {
      this.clearLoadTimer();
      if (this.themeTimer) clearTimeout(this.themeTimer);
    });
  }

  ngOnInit(): void {
    this.startLoadTimer();
  }

  ngOnDestroy(): void {
    this.clearLoadTimer();
  }

  protected t(key: string): string {
    return this.i18nService.t(key);
  }

  protected onFrameLoad(): void {
    if (this.timedOut() || this.providerTimerStarted) return;
    this.providerTimerStarted = true;
    this.startLoadTimer(PROVIDER_READY_TIMEOUT_MS);
  }

  protected retry(): void {
    this.recreateFrame();
  }

  private recreateFrame(): void {
    this.providerTimerStarted = false;
    this.timedOut.set(false);
    this.frames.update((generations) => [(generations[0] ?? 0) + 1]);
    this.startLoadTimer();
  }

  private startLoadTimer(delay = FRAME_LOAD_TIMEOUT_MS): void {
    this.clearLoadTimer();
    if (!this.embed()) return;

    this.loadTimer = setTimeout(() => {
      this.loadTimer = undefined;
      this.timedOut.set(true);
    }, delay);
  }

  private clearLoadTimer(): void {
    if (this.loadTimer) clearTimeout(this.loadTimer);
    this.loadTimer = undefined;
  }
}
