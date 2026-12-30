import { Component, ElementRef, HostListener, ViewChild, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { AuthService } from './core/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  readonly mobileMenuOpen = signal(false);

  @ViewChild('menuToggleBtn') menuToggleBtn?: ElementRef<HTMLButtonElement>;
  @ViewChild('sidebarCloseBtn') sidebarCloseBtn?: ElementRef<HTMLButtonElement>;
  @ViewChild('sidebarEl') sidebarEl?: ElementRef<HTMLElement>;

  navItems = [
    { path: '/', label: 'Overview', exact: true },
    { path: '/users', label: 'Users & Entitlements', exact: false },
    { path: '/signals', label: 'Signals & Moderation', exact: false },
    { path: '/brokers', label: 'Broker Connectors', exact: false },
    { path: '/ai-ops', label: 'AI Operations', exact: false },
    { path: '/copy-trading', label: 'Copy Trading Safety', exact: false },
    { path: '/loyalty-ib', label: 'Loyalty & IB', exact: false },
    { path: '/events', label: 'Events', exact: false },
    { path: '/academy', label: 'Academy', exact: false },
    { path: '/settings', label: 'Feature Flags', exact: false },
  ];

  constructor(public auth: AuthService, public router: Router) {
    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed()
      )
      .subscribe(() => {
        if (this.mobileMenuOpen()) {
          this.mobileMenuOpen.set(false);
        }
      });
  }

  toggleMobileMenu(): void {
    if (this.mobileMenuOpen()) {
      this.closeMobileMenu(true);
    } else {
      this.openMobileMenu();
    }
  }

  openMobileMenu(): void {
    this.mobileMenuOpen.set(true);
    setTimeout(() => this.sidebarCloseBtn?.nativeElement.focus(), 0);
  }

  closeMobileMenu(restoreFocus = false): void {
    if (!this.mobileMenuOpen()) return;
    this.mobileMenuOpen.set(false);
    if (restoreFocus) {
      setTimeout(() => this.menuToggleBtn?.nativeElement.focus(), 0);
    }
  }

  onNavItemClick(): void {
    this.closeMobileMenu(false);
  }

  @HostListener('document:keydown', ['$event'])
  onDocumentKeydown(ev: KeyboardEvent): void {
    if (!this.mobileMenuOpen()) return;
    if (ev.key === 'Escape') {
      ev.preventDefault();
      this.closeMobileMenu(true);
      return;
    }
    if (ev.key !== 'Tab') return;

    const sidebar = this.sidebarEl?.nativeElement;
    if (!sidebar) return;
    const focusable = Array.from(
      sidebar.querySelectorAll<HTMLElement>('button:not([disabled]), a[href], [tabindex]:not([tabindex="-1"])')
    ).filter((el) => getComputedStyle(el).display !== 'none' && getComputedStyle(el).visibility !== 'hidden');
    if (focusable.length === 0) {
      ev.preventDefault();
      return;
    }
    const active = document.activeElement as HTMLElement | null;
    const idx = active ? focusable.indexOf(active) : -1;
    const nextIdx = ev.shiftKey
      ? idx <= 0
        ? focusable.length - 1
        : idx - 1
      : idx === -1 || idx >= focusable.length - 1
        ? 0
        : idx + 1;
    ev.preventDefault();
    focusable[nextIdx].focus();
  }

  onLogout() {
    this.closeMobileMenu(false);
    this.auth.logout();
  }
}
