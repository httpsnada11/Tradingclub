import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../../app/core/auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.token();
  const req = token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
  return next(req).pipe(
    catchError((err) => {
      if (err?.status === 401 && !request.url.includes('/api/v1/auth/')) {
        auth.logout();
      }
      return throwError(() => err);
    })
  );
};
