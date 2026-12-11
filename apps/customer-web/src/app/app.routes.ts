import { Routes } from '@angular/router';
import { APP_ROUTES } from '../modules/registry/module-routes';
import { AuthComponent } from './pages/auth.component';

export const routes: Routes = [
  { path: 'login', component: AuthComponent },
  ...APP_ROUTES,
];
