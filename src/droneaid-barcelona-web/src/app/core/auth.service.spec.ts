import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';

import { AuthService, authGuard } from './auth.service';

const KEY = 'droneaid.user';

describe('AuthService', () => {
  function create(): { auth: AuthService; http: HttpTestingController } {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    return { auth: TestBed.inject(AuthService), http: TestBed.inject(HttpTestingController) };
  }

  beforeEach(() => sessionStorage.clear());
  afterEach(() => sessionStorage.clear());

  it('starts signed out', () => {
    expect(create().auth.user()).toBeNull();
  });

  it('keeps the signed-in user for the browser session', () => {
    const { auth, http } = create();
    auth.login('DAB_Test', 'secret').subscribe();
    const request = http.expectOne('/api/auth/login');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ userName: 'DAB_Test', password: 'secret' });
    request.flush({ userName: 'DAB_Test', role: 'Administrator' });

    expect(auth.user()?.userName).toBe('DAB_Test');
    expect(JSON.parse(sessionStorage.getItem(KEY)!).role).toBe('Administrator');
    http.verify();
  });

  it('does not store a user when the sign-in fails', () => {
    const { auth, http } = create();
    auth.login('DAB_Test', 'wrong').subscribe({ error: () => undefined });
    http.expectOne('/api/auth/login').flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(auth.user()).toBeNull();
    expect(sessionStorage.getItem(KEY)).toBeNull();
  });

  it('forgets the user on sign-out', () => {
    const { auth, http } = create();
    auth.login('DAB_Test', 'secret').subscribe();
    http.expectOne('/api/auth/login').flush({ userName: 'DAB_Test', role: 'Administrator' });

    auth.logout();

    expect(auth.user()).toBeNull();
    expect(sessionStorage.getItem(KEY)).toBeNull();
  });

  it('restores the user after a reload', () => {
    sessionStorage.setItem(KEY, JSON.stringify({ userName: 'DAB_Test', role: 'Administrator' }));
    expect(create().auth.user()?.userName).toBe('DAB_Test');
  });

  it('ignores a damaged stored user', () => {
    sessionStorage.setItem(KEY, '{not json');
    expect(create().auth.user()).toBeNull();
  });
});

describe('authGuard', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
  });
  afterEach(() => sessionStorage.clear());

  const run = () => TestBed.runInInjectionContext(() => authGuard({} as never, {} as never));

  it('sends a signed-out visitor to the login page', () => {
    const result = run() as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(result)).toBe('/login');
  });

  it('lets a signed-in user through', () => {
    TestBed.inject(AuthService).user.set({ userName: 'DAB_Test', role: 'Administrator' });
    expect(run()).toBeTrue();
  });
});
