import { Routes } from '@angular/router';
import { ModuleRegistration } from '../../shared/contracts/module';
import { AppShellComponent } from '../../shell/app-shell/app-shell.component';
import { BareLayoutComponent } from '../../shell/bare-layout/bare-layout.component';
import { ImmersiveLayoutComponent } from '../../shell/immersive-layout/immersive-layout.component';
import { MODULE_REGISTRATIONS } from './module-registry';
import { authGuard } from '../../app/core/auth.guard';

function normalize(route: string): string {
  return route.replace(/^\/+|\/+$/g, '');
}

function byOrder(a: ModuleRegistration, b: ModuleRegistration): number {
  return a.manifest.order - b.manifest.order;
}

/**
 * Builds the router config from manifests. Layout comes from the manifest, and
 * each module is lazy-loaded so it can later become a remote entry point.
 */
export function buildModuleRoutes(registrations: readonly ModuleRegistration[]): Routes {
  const enabled = registrations
    .filter((registration) => registration.manifest.enabled)
    .sort(byOrder);

  const shellModules = enabled.filter((registration) => registration.manifest.layout === 'app-shell');
  const immersiveModules = enabled.filter(
    (registration) => registration.manifest.layout === 'app-shell-immersive',
  );
  const bareModules = enabled.filter((registration) => registration.manifest.layout === 'bare');

  const defaultRoute =
    normalize(shellModules[0]?.manifest.route ?? '') ||
    normalize(immersiveModules[0]?.manifest.route ?? '') ||
    normalize(bareModules[0]?.manifest.route ?? '') ||
    '';

  const shellChildren: Routes = shellModules.map((registration) => ({
    path: normalize(registration.manifest.route),
    loadComponent: registration.loadComponent,
    title: registration.manifest.nameKey,
    data: { moduleId: registration.manifest.id },
  }));

  return [
    ...bareModules.map((registration) => ({
      path: normalize(registration.manifest.route),
      component: BareLayoutComponent,
      canActivate: [authGuard],
      title: registration.manifest.nameKey,
      data: { moduleId: registration.manifest.id },
      children: [{ path: '', loadComponent: registration.loadComponent }],
    })),
    ...immersiveModules.map((registration) => ({
      path: normalize(registration.manifest.route),
      component: ImmersiveLayoutComponent,
      canActivate: [authGuard],
      title: registration.manifest.nameKey,
      data: { moduleId: registration.manifest.id },
      children: [
        {
          path: '',
          loadComponent: registration.loadComponent,
          data: { moduleId: registration.manifest.id },
        },
      ],
    })),
    {
      path: '',
      component: AppShellComponent,
      canActivate: [authGuard],
      children: [
        { path: '', pathMatch: 'full', redirectTo: defaultRoute },
        {
          path: 'connect-mt5',
          title: 'Connect MT5',
          loadComponent: () =>
            import('../broker/pages/connect-mt5-page.component').then(
              (m) => m.ConnectMt5PageComponent,
            ),
        },
        ...shellChildren,
      ],
    },
    { path: '**', redirectTo: defaultRoute },
  ];
}

export const APP_ROUTES: Routes = buildModuleRoutes(MODULE_REGISTRATIONS);
