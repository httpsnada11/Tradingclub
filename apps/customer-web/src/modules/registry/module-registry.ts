import { Injectable, signal } from '@angular/core';
import { ModuleManifest, ModuleRegistration } from '../../shared/contracts/module';
import { brokerRegistration } from '../broker';
import { calendarRegistration } from '../calendar';
import { dashboardRegistration } from '../dashboard';
import { journalRegistration } from '../journal';
import { tradingAiRegistration } from '../trading-ai';

/**
 * The single place that knows every module. Adding a module means adding one
 * registration here; routes and the Apps menu are derived from manifests.
 */
export const MODULE_REGISTRATIONS: readonly ModuleRegistration[] = [
  dashboardRegistration,
  tradingAiRegistration,
  calendarRegistration,
  journalRegistration,
  brokerRegistration,
];

@Injectable({ providedIn: 'root' })
export class ModuleRegistry {
  private readonly registrations = MODULE_REGISTRATIONS;

  readonly navItems = signal<ModuleManifest[]>(
    this.registrations.filter((registration) => registration.manifest.enabled).map((registration) => registration.manifest),
  ).asReadonly();

  all(): ModuleManifest[] {
    return this.registrations.map((registration) => registration.manifest);
  }

  find(id: string): ModuleManifest | null {
    return this.registrations.find((registration) => registration.manifest.id === id)?.manifest ?? null;
  }

  routeFor(id: string): string | null {
    return this.find(id)?.route ?? null;
  }

  currentForUrl(url: string): ModuleManifest | null {
    const path = url.split('?')[0].split('#')[0];

    const matches = this.all().filter(
      (manifest) => path === manifest.route || path.startsWith(`${manifest.route}/`),
    );

    matches.sort((a, b) => b.route.length - a.route.length);
    return matches[0] ?? null;
  }
}
