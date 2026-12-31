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
import { RouterLink } from '@angular/router';
import { Subject, switchMap } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { Mt5StateService } from '../../../shared/mt5/mt5-state.service';
import { EmbedFrameComponent } from '../../../shared/ui/embed-frame/embed-frame.component';
import { ThemeName, ThemeService } from '../../../shared/theme/theme.service';
import { SocialTradingAuthFacade, SocialTradingAuthResult } from '../services/social-trading-auth.facade';
import { SocialTradingEmbedService } from '../services/social-trading-embed.service';

const THEME_DEBOUNCE_MS = 200;

@Component({
  selector: 'app-social-trading-page',
  standalone: true,
  imports: [CommonModule, EmbedFrameComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './social-trading-page.component.html',
  styleUrl: './social-trading-page.component.css',
})
export class SocialTradingPageComponent {
  private readonly themeService = inject(ThemeService);
  private readonly i18nService = inject(I18nService);
  private readonly embedService = inject(SocialTradingEmbedService);
  private readonly authFacade = inject(SocialTradingAuthFacade);
  private readonly mt5State = inject(Mt5StateService);
  private readonly destroyRef = inject(DestroyRef);

  private themeTimer?: ReturnType<typeof setTimeout>;
  private observedTheme: ThemeName | null = this.themeService.theme();
  private readonly appliedTheme = signal<ThemeName>(this.themeService.theme());
  protected readonly reloadToken = signal(0);
  private readonly ssoUrl = signal<string | null>(null);
  private readonly authResult = signal<SocialTradingAuthResult | null>(null);
  private readonly hasResolvedAuth = signal(false);
  private readonly authRequests = new Subject<void>();

  protected readonly isConfigured = computed(() => this.embedService.isConfigured());
  protected readonly publicEmbed = computed(() =>
    this.embedService.build(this.appliedTheme(), this.i18nService.language()),
  );
  protected readonly ssoEmbed = computed(() => this.embedService.buildSso(this.ssoUrl()));
  protected readonly ssoActive = computed(() => this.ssoEmbed() !== null);

  // Until the first auth response arrives the iframe stays unset so its 15s
  // load timer cannot start against the public fallback.
  protected readonly embed = computed(() =>
    this.hasResolvedAuth() ? (this.ssoEmbed() ?? this.publicEmbed()) : null,
  );

  protected readonly connectNotice = computed(() => {
    if (this.ssoActive()) return false;
    if (this.authResult()?.kind === 'no-linked-account') return true;
    if (!this.hasResolvedAuth()) return false;
    if (this.mt5State.loading()) return false;
    return !this.mt5State.accounts().some((account) => (account.accountLogin ?? 0) > 0);
  });

  constructor() {
    this.authRequests
      .pipe(
        switchMap(() => this.authFacade.fetchAuthUrl()),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.applyAuthResult(result));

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
        this.authRequests.next();
      }, THEME_DEBOUNCE_MS);
    });

    this.destroyRef.onDestroy(() => {
      if (this.themeTimer) clearTimeout(this.themeTimer);
    });

    this.authRequests.next();
    this.mt5State.refreshAccounts();
  }

  protected onRetryRequested(): void {
    this.authRequests.next();
  }

  protected t(key: string): string {
    return this.i18nService.t(key);
  }

  private applyAuthResult(result: SocialTradingAuthResult): void {
    const previousUrl = this.embed()?.url ?? null;
    this.authResult.set(result);
    this.ssoUrl.set(result.kind === 'success' ? result.url : null);
    this.hasResolvedAuth.set(true);

    if ((this.embed()?.url ?? null) === previousUrl) {
      this.reloadToken.update((value) => value + 1);
    }
  }
}
