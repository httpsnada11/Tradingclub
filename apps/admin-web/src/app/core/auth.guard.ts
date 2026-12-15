import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = auth.currentUser();
  if (auth.isLoggedIn() && user?.role === 'admin') {
    return true;
  }
  return router.createUrlTree(['/login']);
};
