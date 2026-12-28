import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { EmbedFrameComponent } from '../../../shared/ui/embed-frame/embed-frame.component';
import { ThemeName, ThemeService } from '../../../shared/theme/theme.service';
import { TradingCalculatorEmbedService } from '../services/trading-calculator-embed.service';

const FRAME_LOAD_TIMEOUT_MS = 8_000;
const THEME_DEBOUNCE_MS = 200;

@Component({
  selector: 'app-trading-calculator-page',
  standalone: true,
  imports: [CommonModule, EmbedFrameComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './trading-calculator-page.component.html',
  styleUrl: './trading-calculator-page.component.css',
})
export class TradingCalculatorPageComponent {
  private readonly themeService = inject(ThemeService);
  private readonly i18nService = inject(I18nService);
  private readonly embedService = inject(TradingCalculatorEmbedService);
  private readonly destroyRef = inject(DestroyRef);

  private themeTimer?: ReturnType<typeof setTimeout>;
  private observedTheme: ThemeName | null = this.themeService.theme();
  private readonly appliedTheme = signal<ThemeName>(this.themeService.theme());
  protected readonly reloadToken = signal(0);

  protected readonly embed = computed(() =>
    this.embedService.build(this.appliedTheme(), this.i18nService.language()),
  );

  constructor() {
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
        this.reloadToken.update((value) => value + 1);
      }, THEME_DEBOUNCE_MS);
    });

    this.destroyRef.onDestroy(() => {
      if (this.themeTimer) clearTimeout(this.themeTimer);
    });
  }

  protected t(key: string): string {
    return this.i18nService.t(key);
  }
}
