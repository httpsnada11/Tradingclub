import { Routes } from '@angular/router';
import { APP_ROUTES } from '../modules/registry/module-routes';
import { AuthComponent } from './pages/auth.component';

export const routes: Routes = [
  { path: 'login', component: AuthComponent },
  {
    path: 'verify/:code',
    loadComponent: () =>
      import('../modules/academy/components/certificate-verify/certificate-verify.component').then(
        (m) => m.AcademyCertificateVerifyComponent,
      ),
  },
  ...APP_ROUTES,
];
