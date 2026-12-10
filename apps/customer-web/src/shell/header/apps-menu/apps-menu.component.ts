import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostListener,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { ModuleRegistry } from '../../../modules/registry/module-registry';
import { AuthService } from '../../../shared/auth/auth.service';
import { LanguageCode } from '../../../shared/i18n/languages';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { ThemeService } from '../../../shared/theme/theme.service';
import { ModuleManifest } from '../../../shared/contracts/module';
import { IconComponent } from '../../../shared/ui/icon/icon.component';

@Component({
  selector: 'app-apps-menu',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './apps-menu.component.html',
  styleUrl: './apps-menu.component.css',
})
export class AppsMenuComponent {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly registry = inject(ModuleRegistry);
  private readonly router = inject(Router);

  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  protected readonly i18n = inject(I18nService);
  protected readonly languages = this.i18n.languages;

  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('trigger');
  private readonly panel = viewChild<ElementRef<HTMLElement>>('panel');

  protected readonly open = signal(false);
  protected readonly search = signal('');
  protected readonly unreadNotifications = signal(12);

  protected readonly notificationBadge = computed(() => {
    const count = this.unreadNotifications();
    return count > 9 ? '9+' : String(count);
  });

  protected readonly modules = computed(() => {
    this.i18n.language();
    const term = this.search().trim().toLowerCase();

    return this.registry
      .navItems()
      .filter((module) => {
        if (!term) {
          return true;
        }

        return (
          this.moduleName(module).toLowerCase().includes(term) ||
          this.moduleDescription(module).toLowerCase().includes(term)
        );
      });
  });

  protected moduleName(module: ModuleManifest): string {
    return this.i18n.t(`module.${module.id}.name`, undefined, module.name);
  }

  protected moduleDescription(module: ModuleManifest): string {
    return this.i18n.t(`module.${module.id}.description`, undefined, module.description ?? '');
  }

  protected toggle(): void {
    if (this.open()) {
      this.close();
      return;
    }

    this.open.set(true);
    setTimeout(() => this.focusSearch(), 0);
  }

  protected close(): void {
    this.open.set(false);
    this.search.set('');
    this.trigger()?.nativeElement.focus();
  }

  protected onSearch(event: Event): void {
    this.search.set((event.target as HTMLInputElement).value);
  }

  protected setLanguage(code: LanguageCode): void {
    this.i18n.use(code);
  }

  protected toggleTheme(): void {
    this.theme.toggle();
  }

  protected logout(): void {
    this.auth.logout();
    this.close();
    void this.router.navigateByUrl('/');
  }

  protected onTriggerKeydown(event: KeyboardEvent): void {
    if (event.key === 'ArrowDown' || event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      if (!this.open()) {
        this.open.set(true);
      }
      setTimeout(() => this.focusSearch(), 0);
    }
  }

  protected onPanelKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.preventDefault();
      this.close();
      return;
    }

    const items = this.menuItems();
    if (items.length === 0) {
      return;
    }

    const active = document.activeElement as HTMLElement | null;
    const index = active ? items.indexOf(active) : -1;

    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        items[(index + 1 + items.length) % items.length]?.focus();
        break;
      case 'ArrowUp':
        event.preventDefault();
        items[(index - 1 + items.length) % items.length]?.focus();
        break;
      case 'Home':
        event.preventDefault();
        items[0]?.focus();
        break;
      case 'End':
        event.preventDefault();
        items[items.length - 1]?.focus();
        break;
      default:
        break;
    }
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: MouseEvent): void {
    if (!this.open()) {
      return;
    }

    if (!this.host.nativeElement.contains(event.target as Node)) {
      this.open.set(false);
      this.search.set('');
    }
  }

  @HostListener('document:keydown.escape')
  protected onDocumentEscape(): void {
    if (this.open()) {
      this.close();
    }
  }

  private focusSearch(): void {
    this.panel()?.nativeElement.querySelector<HTMLInputElement>('input')?.focus();
  }

  private menuItems(): HTMLElement[] {
    const panel = this.panel()?.nativeElement;
    return panel ? Array.from(panel.querySelectorAll<HTMLElement>('[role="menuitem"]')) : [];
  }
}
