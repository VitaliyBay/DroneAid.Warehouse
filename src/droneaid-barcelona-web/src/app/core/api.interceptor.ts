import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

import { AuthService } from './auth.service';

/**
 * - Every API call carries `X-Requested-With`: the API refuses state-changing calls without it, which a page on
 *   another site cannot add (a second defence against cross-site request forgery, next to the SameSite cookie).
 * - A 401 from anywhere but the sign-in calls means the session ended (expired, signed out elsewhere, account
 *   deactivated): forget the user and go to the sign-in page.
 * - Donor calls (/api/donor/) are not staff calls: their 401 is handled by the donor page itself.
 * - A 403 saying the temporary password must be replaced sends the person to the change-password page.
 */
export const apiInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!request.url.startsWith('/api/')) {
    return next(request);
  }

  return next(request.clone({ setHeaders: { 'X-Requested-With': 'DroneAid' } })).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && !request.url.startsWith('/api/auth/') && !request.url.startsWith('/api/donor/')) {
        auth.clear();
        void router.navigateByUrl('/login');
      }
      if (
        error instanceof HttpErrorResponse &&
        error.status === 403 &&
        (error.error as { code?: string } | null)?.code === 'auth.passwordChangeRequired'
      ) {
        const user = auth.user();
        if (user) {
          auth.user.set({ ...user, mustChangePassword: true });
        }
        void router.navigateByUrl('/change-password');
      }
      return throwError(() => error);
    })
  );
};
