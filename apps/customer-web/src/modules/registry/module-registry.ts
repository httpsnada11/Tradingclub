import { Injectable, signal } from '@angular/core';
import { ModuleManifest, ModuleRegistration } from '../../shared/contracts/module';
import { academyRegistration } from '../academy';
import { aiAgentRegistration } from '../ai-agent';
import { brokerRegistration } from '../broker';
import { calendarRegistration } from '../calendar';
import { communityRegistration } from '../community';
import { dashboardRegistration } from '../dashboard';
import { eventsRegistration } from '../events';
import { firstStepsRegistration } from '../first-steps';
import { gamesRegistration } from '../games';
import { ibDeskRegistration } from '../ib-desk';
import { journalRegistration } from '../journal';
import { loyaltyRegistration } from '../loyalty';
import { marketAnalysisRegistration } from '../market-analysis';
import { newsRegistration } from '../news';
import { optimusPrimeRegistration } from '../optimus-prime';
import { quantRegistration } from '../quant';
import { socialTradingRegistration } from '../social-trading';
import { strategiesScannersRegistration } from '../strategies-scanners';
import { telegramAccessRegistration } from '../telegram-access';
import { tradingAiRegistration } from '../trading-ai';
import { tradingCalculatorRegistration } from '../trading-calculator';
import { tradingViewRegistration } from '../tradingview';
import { zoomRegistration } from '../zoom';

/**
 * The single place that knows every module. Adding a module means adding one
 * registration here; routes and the Apps menu are derived from manifests.
 */
export const MODULE_REGISTRATIONS: readonly ModuleRegistration[] = [
  dashboardRegistration,
  firstStepsRegistration,
  journalRegistration,
  tradingAiRegistration,
  aiAgentRegistration,
  newsRegistration,
  communityRegistration,
  telegramAccessRegistration,
  ibDeskRegistration,
  loyaltyRegistration,
  quantRegistration,
  zoomRegistration,
  eventsRegistration,
  socialTradingRegistration,
  calendarRegistration,
  tradingViewRegistration,
  marketAnalysisRegistration,
  academyRegistration,
  gamesRegistration,
  tradingCalculatorRegistration,
  optimusPrimeRegistration,
  strategiesScannersRegistration,
  brokerRegistration,
];

function byOrder(a: ModuleManifest, b: ModuleManifest): number {
  return a.order - b.order;
}

@Injectable({ providedIn: 'root' })
export class ModuleRegistry {
  private readonly registrations = MODULE_REGISTRATIONS;

  readonly navItems = signal<ModuleManifest[]>(
    this.registrations
      .filter((registration) => registration.manifest.enabled)
      .map((registration) => registration.manifest)
      .sort(byOrder),
  ).asReadonly();

  all(): ModuleManifest[] {
    return this.registrations.map((registration) => registration.manifest).sort(byOrder);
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
