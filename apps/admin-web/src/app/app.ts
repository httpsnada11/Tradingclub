import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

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
    { path: '/settings', label: 'Feature Flags', exact: false },
  ];
}
