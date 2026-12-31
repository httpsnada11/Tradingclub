import { Routes } from '@angular/router';
import { APP_ROUTES } from '../modules/registry/module-routes';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./pages/auth.component').then((m) => m.AuthComponent),
  },
  {
    path: 'verify/:code',
    loadComponent: () =>
      import('../modules/academy/components/certificate-verify/certificate-verify.component').then(
        (m) => m.AcademyCertificateVerifyComponent,
      ),
  },
  ...APP_ROUTES,
];
