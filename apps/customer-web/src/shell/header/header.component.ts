import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs';
import { ModuleRegistry } from '../../modules/registry/module-registry';
import { AuthService } from '../../app/core/auth.service';
import { APP_CONFIG } from '../../shared/config/app-config';
import { I18nService } from '../../shared/i18n/i18n.service';
import { LanguageCode } from '../../shared/i18n/languages';
import { ThemeService } from '../../shared/theme/theme.service';
import { IconComponent } from '../../shared/ui/icon/icon.component';
import { AppsMenuComponent } from './apps-menu/apps-menu.component';
import { Mt5AccountSwitcherComponent } from './mt5-switcher/mt5-account-switcher.component';

@Component({
  selector: 'app-header',
  standalone: true,
  imports: [RouterLink, IconComponent, AppsMenuComponent, Mt5AccountSwitcherComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './header.component.html',
  styleUrl: './header.component.css',
})
export class HeaderComponent {
  private readonly router = inject(Router);
  private readonly registry = inject(ModuleRegistry);

  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  protected readonly i18n = inject(I18nService);

  protected readonly config = APP_CONFIG;
  protected readonly languages = this.i18n.languages;
  protected readonly unreadNotifications = signal(12);

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  protected readonly breadcrumb = computed(() => {
    this.i18n.language();
    const manifest = this.registry.currentForUrl(this.currentUrl());
    return manifest
      ? this.i18n.t(manifest.nameKey)
      : this.i18n.t('header.home');
  });

  protected readonly notificationBadge = computed(() => {
    const count = this.unreadNotifications();
    return count > 9 ? '9+' : String(count);
  });

  protected readonly userInitials = computed(() => {
    const name = this.auth.user()?.fullName ?? '';
    const parts = name.trim().split(/\s+/).filter(Boolean);

    if (parts.length === 0) {
      return '??';
    }

    const first = parts[0].charAt(0);
    const last = parts.length > 1 ? parts[parts.length - 1].charAt(0) : '';

    return `${first}${last}`.toUpperCase();
  });

  protected onLanguageChange(event: Event): void {
    this.i18n.use((event.target as HTMLSelectElement).value as LanguageCode);
  }

  protected toggleTheme(): void {
    this.theme.toggle();
  }

  protected logout(): void {
    this.auth.logout();
  }
}
