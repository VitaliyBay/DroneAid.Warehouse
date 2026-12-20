import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';

import { apiInterceptor } from './api.interceptor';
import { AuthService, authGuard, permissionGuard, signedInGuard } from './auth.service';
import { LoginResponse, Permission } from './models';

const ALL: Permission[] = ['drones.view', 'drones.edit', 'stock.view', 'stock.manage', 'users.manage'];
const person = (permissions: Permission[], mustChangePassword = false): LoginResponse => ({
  userName: 'mentor',
  role: 'Mentor',
  permissions,
  mustChangePassword
});

describe('AuthService', () => {
  function create(): { auth: AuthService; http: HttpTestingController } {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([apiInterceptor])), provideHttpClientTesting(), provideRouter([])]
    });
    return { auth: TestBed.inject(AuthService), http: TestBed.inject(HttpTestingController) };
  }

  it('starts signed out', () => {
    expect(create().auth.user()).toBeNull();
  });

  it('keeps nothing about the session in the browser storage', () => {
    const { auth, http } = create();
    auth.login('mentor', 'secret').subscribe();
    http.expectOne('/api/auth/login').flush({ userName: 'mentor', role: 'SuperAdmin', permissions: [...ALL], mustChangePassword: false });

    expect(auth.user()?.userName).toBe('mentor');
    expect(sessionStorage.length).toBe(0);
    expect(localStorage.getItem('droneaid.user')).toBeNull();
  });

  it('signs in with the credentials and the request header the API requires', () => {
    const { auth, http } = create();
    auth.login('mentor', 'secret').subscribe();

    const request = http.expectOne('/api/auth/login');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ userName: 'mentor', password: 'secret' });
    expect(request.request.headers.get('X-Requested-With')).toBe('DroneAid');
    request.flush({ userName: 'mentor', role: 'SuperAdmin', permissions: [...ALL], mustChangePassword: false });
    http.verify();
  });

  it('does not store a user when the sign-in fails, and does not redirect', () => {
    const { auth, http } = create();
    const navigate = spyOn(TestBed.inject(Router), 'navigateByUrl');
    auth.login('mentor', 'wrong').subscribe({ error: () => undefined });
    http.expectOne('/api/auth/login').flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(auth.user()).toBeNull();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('picks up a session that is still valid when the app starts', async () => {
    const { auth, http } = create();
    const restoring = auth.restore();
    http.expectOne('/api/auth/me').flush({ userName: 'mentor', role: 'SuperAdmin', permissions: [...ALL], mustChangePassword: false });
    await restoring;

    expect(auth.user()?.userName).toBe('mentor');
  });

  it('starts signed out when there is no valid session', async () => {
    const { auth, http } = create();
    const restoring = auth.restore();
    http.expectOne('/api/auth/me').flush({ code: 'auth.required' }, { status: 401, statusText: 'Unauthorized' });
    await restoring;

    expect(auth.user()).toBeNull();
  });

  it('ends the session on the server when signing out', () => {
    const { auth, http } = create();
    auth.user.set({ userName: 'mentor', role: 'SuperAdmin', permissions: [...ALL], mustChangePassword: false });

    auth.logout().subscribe();
    const request = http.expectOne('/api/auth/logout');
    expect(request.request.method).toBe('POST');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(auth.user()).toBeNull();
  });

  it('forgets the user on sign-out even if the server cannot be reached', () => {
    const { auth, http } = create();
    auth.user.set({ userName: 'mentor', role: 'SuperAdmin', permissions: [...ALL], mustChangePassword: false });

    auth.logout().subscribe();
    http.expectOne('/api/auth/logout').error(new ProgressEvent('error'));

    expect(auth.user()).toBeNull();
  });
});

describe('apiInterceptor', () => {
  function create() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([apiInterceptor])), provideHttpClientTesting(), provideRouter([])]
    });
    return {
      auth: TestBed.inject(AuthService),
      router: TestBed.inject(Router),
      http: TestBed.inject(HttpTestingController),
      client: TestBed.inject(HttpClient)
    };
  }

  it('sends the user to the sign-in page when a call says the session ended', () => {
    const { auth, router, http, client } = create();
    const navigate = spyOn(router, 'navigateByUrl').and.resolveTo(true);
    auth.user.set({ userName: 'mentor', role: 'SuperAdmin', permissions: [...ALL], mustChangePassword: false });

    client.get('/api/drones').subscribe({ error: () => undefined });
    http.expectOne('/api/drones').flush({ code: 'auth.required' }, { status: 401, statusText: 'Unauthorized' });

    expect(auth.user()).toBeNull();
    expect(navigate).toHaveBeenCalledWith('/login');
  });

  it('adds the request header to API calls only', () => {
    const { http, client } = create();

    client.get('/api/drones').subscribe();
    client.get('/brand/logo.png').subscribe();

    expect(http.expectOne('/api/drones').request.headers.get('X-Requested-With')).toBe('DroneAid');
    expect(http.expectOne('/brand/logo.png').request.headers.has('X-Requested-With')).toBeFalse();
  });
});

describe('authGuard', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
  });

  const run = () => TestBed.runInInjectionContext(() => authGuard({} as never, {} as never));

  it('sends a signed-out visitor to the login page', () => {
    const result = run() as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(result)).toBe('/login');
  });

  it('lets a signed-in user through', () => {
    TestBed.inject(AuthService).user.set({ userName: 'mentor', role: 'SuperAdmin', permissions: [...ALL], mustChangePassword: false });
    expect(run()).toBeTrue();
  });
});

describe('permissions', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([apiInterceptor])), provideHttpClientTesting(), provideRouter([])]
    });
  });

  const url = (result: unknown) => TestBed.inject(Router).serializeUrl(result as UrlTree);
  const guard = (permission: Permission) => TestBed.runInInjectionContext(() => permissionGuard(permission)({} as never, {} as never));

  it('says what the signed-in person may do, and nothing when signed out', () => {
    const auth = TestBed.inject(AuthService);
    expect(auth.can('drones.view')).toBeFalse();

    auth.user.set(person(['drones.view']));

    expect(auth.can('drones.view')).toBeTrue();
    expect(auth.can('drones.edit')).toBeFalse();
  });

  it('keeps a person with a temporary password on the change-password page', () => {
    TestBed.inject(AuthService).user.set(person(['drones.view'], true));

    expect(url(TestBed.runInInjectionContext(() => authGuard({} as never, {} as never)))).toBe('/change-password');
    expect(TestBed.runInInjectionContext(() => signedInGuard({} as never, {} as never))).toBeTrue();
  });

  it('lets a page through only to people with its permission', () => {
    const auth = TestBed.inject(AuthService);
    auth.user.set(person(['drones.view']));
    expect(url(guard('users.manage'))).toBe('/drones');

    auth.user.set(person(['drones.view', 'users.manage']));
    expect(guard('users.manage')).toBeTrue();
  });

  it('ends the temporary-password restriction once the password is changed', () => {
    const auth = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpTestingController);
    auth.user.set(person(['drones.view'], true));

    auth.changePassword('old-password', 'a-new-long-password').subscribe();
    const request = http.expectOne('/api/auth/change-password');
    expect(request.request.body).toEqual({ currentPassword: 'old-password', newPassword: 'a-new-long-password' });
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(auth.user()?.mustChangePassword).toBeFalse();
  });

  it('sends the person to the change-password page when the API asks for it', () => {
    const auth = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const http = TestBed.inject(HttpTestingController);
    const navigate = spyOn(router, 'navigateByUrl').and.resolveTo(true);
    auth.user.set(person(['drones.view']));

    TestBed.inject(HttpClient).get('/api/drones').subscribe({ error: () => undefined });
    http.expectOne('/api/drones').flush({ code: 'auth.passwordChangeRequired' }, { status: 403, statusText: 'Forbidden' });

    expect(auth.user()?.mustChangePassword).toBeTrue();
    expect(navigate).toHaveBeenCalledWith('/change-password');
  });
});
