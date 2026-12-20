import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, finalize, firstValueFrom, Observable, of, tap } from 'rxjs';

import { LoginResponse } from './models';

/**
 * Who is signed in. The session itself is an HttpOnly cookie that only the server can read, so the app asks the
 * API (GET /api/auth/me) instead of remembering anything in the browser.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  readonly user = signal<LoginResponse | null>(null);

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

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.user() ? true : inject(Router).createUrlTree(['/login']);
};
