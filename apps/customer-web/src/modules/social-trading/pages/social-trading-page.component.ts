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
import { SocialTradingEmbedService } from '../services/social-trading-embed.service';

const THEME_DEBOUNCE_MS = 200;

@Component({
  selector: 'app-social-trading-page',
  standalone: true,
  imports: [CommonModule, EmbedFrameComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './social-trading-page.component.html',
  styleUrl: './social-trading-page.component.css',
})
export class SocialTradingPageComponent {
  private readonly themeService = inject(ThemeService);
  private readonly i18nService = inject(I18nService);
  private readonly embedService = inject(SocialTradingEmbedService);
  private readonly destroyRef = inject(DestroyRef);

  private themeTimer?: ReturnType<typeof setTimeout>;
  private observedTheme: ThemeName | null = this.themeService.theme();
  private readonly appliedTheme = signal<ThemeName>(this.themeService.theme());
  protected readonly reloadToken = signal(0);

  protected readonly isConfigured = computed(() => this.embedService.isConfigured());
  protected readonly embed = computed(() =>
    this.embedService.build(this.appliedTheme(), this.i18nService.language()),
  );

  constructor() {
    effect(() => {
      const nextTheme = this.themeService.theme();
      if (nextTheme === this.observedTheme) return;
      this.observedTheme = nextTheme;
      if (!this.embedService.lightThemeSupported) return;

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
