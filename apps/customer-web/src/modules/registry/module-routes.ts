import { Routes } from '@angular/router';
import { ModuleRegistration } from '../../shared/contracts/module';
import { AppShellComponent } from '../../shell/app-shell/app-shell.component';
import { BareLayoutComponent } from '../../shell/bare-layout/bare-layout.component';
import { MODULE_REGISTRATIONS } from './module-registry';

function normalize(route: string): string {
  return route.replace(/^\/+|\/+$/g, '');
}

/**
 * Builds the router config from manifests. Layout comes from the manifest, and
 * each module is lazy-loaded so it can later become a remote entry point.
 */
export function buildModuleRoutes(registrations: readonly ModuleRegistration[]): Routes {
  const enabled = registrations.filter((registration) => registration.manifest.enabled);
  const shellModules = enabled.filter((registration) => registration.manifest.layout === 'app-shell');
  const bareModules = enabled.filter((registration) => registration.manifest.layout === 'bare');

  const defaultRoute =
    normalize(shellModules[0]?.manifest.route ?? '') ||
    normalize(bareModules[0]?.manifest.route ?? '') ||
    '';

  const shellChildren: Routes = shellModules.map((registration) => ({
    path: normalize(registration.manifest.route),
    loadComponent: registration.loadComponent,
    title: registration.manifest.name,
    data: { moduleId: registration.manifest.id },
  }));

  return [
    ...bareModules.map((registration) => ({
      path: normalize(registration.manifest.route),
      component: BareLayoutComponent,
      title: registration.manifest.name,
      data: { moduleId: registration.manifest.id },
      children: [{ path: '', loadComponent: registration.loadComponent }],
    })),
    {
      path: '',
      component: AppShellComponent,
      children: [
        { path: '', pathMatch: 'full', redirectTo: defaultRoute },
        ...shellChildren,
      ],
    },
    { path: '**', redirectTo: defaultRoute },
  ];
}

export const APP_ROUTES: Routes = buildModuleRoutes(MODULE_REGISTRATIONS);
