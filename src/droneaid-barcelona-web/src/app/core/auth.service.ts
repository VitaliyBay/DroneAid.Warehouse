import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, finalize, firstValueFrom, Observable, of, tap } from 'rxjs';

import { LoginResponse, Permission } from './models';

/**
 * Who is signed in. The session itself is an HttpOnly cookie that only the server can read, so the app asks the
 * API (GET /api/auth/me) instead of remembering anything in the browser.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  readonly user = signal<LoginResponse | null>(null);

  /** Whether the signed-in person may do something. Only decides what the screens show: the API checks every call. */
  can(permission: Permission): boolean {
    return this.user()?.permissions.includes(permission) ?? false;
  }

  /** Changes the own password; the temporary-password restriction ends with it. */
  changePassword(currentPassword: string, newPassword: string): Observable<unknown> {
    return this.http.post('/api/auth/change-password', { currentPassword, newPassword }).pipe(
      tap(() => {
        const user = this.user();
        if (user) {
          this.user.set({ ...user, mustChangePassword: false });
        }
      })
    );
  }

  /** Runs once when the app starts: picks up a session that is still valid (for example after a reload). */
  async restore(): Promise<void> {
    const user = await firstValueFrom(
      this.http.get<LoginResponse>('/api/auth/me').pipe(catchError(() => of(null)))
    );
    this.user.set(user);
  }

  login(userName: string, password: string): Observable<LoginResponse> {
    return this.http
      .post<LoginResponse>('/api/auth/login', { userName, password })
      .pipe(tap((user) => this.user.set(user)));
  }

  /** Ends the session on the server too; the app forgets the user even if that request fails. */
  logout(): Observable<unknown> {
    return this.http.post('/api/auth/logout', null).pipe(
      catchError(() => of(null)),
      finalize(() => this.clear())
    );
  }

  /** Forgets the user (the server has already ended the session, or it expired). */
  clear(): void {
    this.user.set(null);
  }
}

/** Signed in, and past the temporary password (until then the only page is the change-password one). */
export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const user = auth.user();
  if (!user) {
    return inject(Router).createUrlTree(['/login']);
  }
  return user.mustChangePassword ? inject(Router).createUrlTree(['/change-password']) : true;
};

/** Signed in (also with a temporary password): for the change-password page. */
export const signedInGuard: CanActivateFn = () =>
  inject(AuthService).user() ? true : inject(Router).createUrlTree(['/login']);

/** The page needs a permission; without it the person lands on the drone list. */
export const permissionGuard =
  (permission: Permission): CanActivateFn =>
  (route, state) => {
    const result = authGuard(route, state);
    if (result !== true) {
      return result;
    }
    return inject(AuthService).can(permission) ? true : inject(Router).createUrlTree(['/drones']);
  };
