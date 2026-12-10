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
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter } from 'rxjs';
import { ModuleAccessService } from '../../../modules/registry/module-access.service';
import { ModuleRegistry } from '../../../modules/registry/module-registry';
import { AuthService } from '../../../shared/auth/auth.service';
import { ModuleManifest } from '../../../shared/contracts/module';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { LanguageCode } from '../../../shared/i18n/languages';
import { ThemeService } from '../../../shared/theme/theme.service';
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

  protected readonly access = inject(ModuleAccessService);
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  protected readonly i18n = inject(I18nService);
  protected readonly languages = this.i18n.languages;

  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('trigger');
  private readonly panel = viewChild<ElementRef<HTMLElement>>('panel');
  private readonly lockedDialog = viewChild<ElementRef<HTMLElement>>('lockedDialog');

  protected readonly open = signal(false);
  protected readonly search = signal('');
  protected readonly lockedModule = signal<ModuleManifest | null>(null);
  protected readonly unreadNotifications = signal(12);
  private lastFocused: HTMLElement | null = null;

  protected readonly appsCount = computed(() => this.registry.navItems().length);

  protected readonly notificationBadge = computed(() => {
    const count = this.unreadNotifications();
    return count > 9 ? '9+' : String(count);
  });

  protected readonly modules = computed(() => {
    this.i18n.language();
    this.access.catalog();
    const term = this.search().trim().toLowerCase();

    return this.registry.navItems().filter((module) => {
      if (!term) {
        return true;
      }

      return (
        this.moduleName(module).toLowerCase().includes(term) ||
        this.moduleDescription(module).toLowerCase().includes(term)
      );
    });
  });

  constructor() {
    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.dismiss());
  }

  protected moduleName(module: ModuleManifest): string {
    return this.i18n.t(module.nameKey);
  }

  protected moduleDescription(module: ModuleManifest): string {
    return this.i18n.t(module.descriptionKey);
  }

  protected isLocked(module: ModuleManifest): boolean {
    return this.access.isLocked(module.id);
  }

  protected toggle(): void {
    if (this.open()) {
      this.close();
      return;
    }

    this.open.set(true);
    this.access.load();
    setTimeout(() => this.focusSearch(), 0);
  }

  protected close(): void {
    this.dismiss();
    this.trigger()?.nativeElement.focus();
  }

  protected openLocked(module: ModuleManifest): void {
    this.lastFocused = document.activeElement as HTMLElement | null;
    this.lockedModule.set(module);
    setTimeout(() => {
      this.lockedDialog()?.nativeElement.querySelector<HTMLElement>('[data-dialog-primary]')?.focus();
    }, 0);
  }

  protected closeLocked(): void {
    this.lockedModule.set(null);
    setTimeout(() => {
      (this.lastFocused ?? this.trigger()?.nativeElement)?.focus();
      this.lastFocused = null;
    }, 0);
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
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      if (!this.open()) {
        this.open.set(true);
        this.access.load();
      }
      setTimeout(() => this.focusSearch(), 0);
    }
  }

  protected onPanelKeydown(event: KeyboardEvent): void {
    if (this.lockedModule()) {
      return;
    }

    if (event.key === 'Escape') {
      event.preventDefault();
      this.close();
      return;
    }

    if (event.key === 'Tab') {
      this.trapFocus(event, this.panel()?.nativeElement);
      return;
    }

    if (!event.key.startsWith('Arrow') && event.key !== 'Home' && event.key !== 'End') {
      return;
    }

    const items = this.menuItems();
    if (items.length === 0) {
      return;
    }

    const active = document.activeElement as HTMLElement | null;
    const index = active ? items.indexOf(active) : -1;
    const columns = this.gridColumns();
    let target = index;

    switch (event.key) {
      case 'ArrowRight':
        target = index < 0 ? 0 : index + 1;
        break;
      case 'ArrowLeft':
        target = index < 0 ? 0 : index - 1;
        break;
      case 'ArrowDown':
        target = index < 0 ? 0 : index + columns;
        break;
      case 'ArrowUp':
        target = index < 0 ? 0 : index - columns;
        break;
      case 'Home':
        target = 0;
        break;
      case 'End':
        target = items.length - 1;
        break;
      default:
        return;
    }

    event.preventDefault();
    items[Math.max(0, Math.min(items.length - 1, target))]?.focus();
  }

  protected onDialogKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.preventDefault();
      this.closeLocked();
      return;
    }

    if (event.key === 'Tab') {
      this.trapFocus(event, this.lockedDialog()?.nativeElement);
    }
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: MouseEvent): void {
    if (!this.open()) {
      return;
    }

    if (!this.host.nativeElement.contains(event.target as Node)) {
      this.dismiss();
    }
  }

  @HostListener('document:keydown.escape')
  protected onDocumentEscape(): void {
    if (this.lockedModule()) {
      this.closeLocked();
      return;
    }

    if (this.open()) {
      this.close();
    }
  }

  private dismiss(): void {
    this.open.set(false);
    this.search.set('');
    this.lockedModule.set(null);
  }

  private focusSearch(): void {
    this.panel()?.nativeElement.querySelector<HTMLInputElement>('input')?.focus();
  }

  private menuItems(): HTMLElement[] {
    const panel = this.panel()?.nativeElement;
    return panel ? Array.from(panel.querySelectorAll<HTMLElement>('[data-app-item]')) : [];
  }

  private gridColumns(): number {
    const grid = this.panel()?.nativeElement.querySelector<HTMLElement>('.apps-grid');
    if (!grid) {
      return 1;
    }

    return Math.max(1, getComputedStyle(grid).gridTemplateColumns.split(' ').filter(Boolean).length);
  }

  private trapFocus(event: KeyboardEvent, container: HTMLElement | undefined): void {
    if (!container) {
      return;
    }

    const focusable = Array.from(
      container.querySelectorAll<HTMLElement>(
        'a[href], button:not([disabled]), input, select, textarea, [tabindex]:not([tabindex="-1"])',
      ),
    ).filter((element) => element.getClientRects().length > 0);

    if (focusable.length === 0) {
      return;
    }

    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    const active = document.activeElement;

    if (event.shiftKey && active === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && active === last) {
      event.preventDefault();
      first.focus();
    }
  }
}
