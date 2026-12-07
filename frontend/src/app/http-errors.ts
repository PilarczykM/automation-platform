import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

import { HANDLED } from './api';
import { Auth } from './auth';
import { Messages } from './messages';

const AUTH_PATHS = ['/api/auth/login', '/api/auth/me'];

export const httpErrors: HttpInterceptorFn = (req, next) => {
  const messages = inject(Messages);
  const auth = inject(Auth);
  const router = inject(Router);
  return next(req).pipe(
    catchError((err: unknown) => {
      if (err instanceof HttpErrorResponse) {
        const path = new URL(req.url, location.origin).pathname;
        let handled = false;
        if (err.status === 0) {
          messages.alert('Brak połączenia z serwerem.');
          handled = true;
        } else if (err.status >= 500) {
          messages.alert(`Wystąpił błąd serwera (${err.status}). Spróbuj ponownie.`);
          handled = true;
        } else if (err.status === 401 && !AUTH_PATHS.includes(path)) {
          auth.setUser(null);
          void router.navigateByUrl('/login');
          handled = true;
        }
        if (handled) {
          (err as unknown as Record<symbol, boolean>)[HANDLED] = true;
        }
      }
      return throwError(() => err);
    }),
  );
};
