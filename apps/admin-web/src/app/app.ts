import { Component } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  navItems = [
    { path: '/', label: 'Overview', exact: true },
    { path: '/users', label: 'Users & Entitlements', exact: false },
    { path: '/signals', label: 'Signals & Moderation', exact: false },
    { path: '/brokers', label: 'Broker Connectors', exact: false },
    { path: '/ai-ops', label: 'AI Operations', exact: false },
    { path: '/copy-trading', label: 'Copy Trading Safety', exact: false },
    { path: '/loyalty-ib', label: 'Loyalty & IB', exact: false },
    { path: '/events', label: 'Events', exact: false },
    { path: '/settings', label: 'Feature Flags', exact: false },
  ];

  constructor(public auth: AuthService, public router: Router) {}

  onLogout() {
    this.auth.logout();
  }
}
