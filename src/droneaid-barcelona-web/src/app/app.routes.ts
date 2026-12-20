import { Routes } from '@angular/router';

import { authGuard, permissionGuard, signedInGuard } from './core/auth.service';
import { DroneDetailComponent } from './pages/drone-detail.component';
import { DroneFormComponent } from './pages/drone-form.component';
import { DronesListComponent } from './pages/drones-list.component';
import { LoginComponent } from './pages/login.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent, data: { titleKey: 'title.login' } },
  { path: 'drones', component: DronesListComponent, canActivate: [authGuard], data: { titleKey: 'title.list' } },
  { path: 'drones/new', component: DroneFormComponent, canActivate: [permissionGuard('drones.edit')], data: { titleKey: 'title.new' } },
  { path: 'drones/:id', component: DroneDetailComponent, canActivate: [authGuard], data: { titleKey: 'title.detail' } },
  { path: 'drones/:id/edit', component: DroneFormComponent, canActivate: [permissionGuard('drones.edit')], data: { titleKey: 'title.edit' } },
  {
    path: 'donor/:token',
    loadComponent: () => import('./pages/donor-view.component').then((m) => m.DonorViewComponent),
    data: { titleKey: 'title.donor' }
  },
  { path: 'accounts', loadComponent: () => import('./pages/accounts.component').then((m) => m.AccountsComponent), canActivate: [permissionGuard('users.manage')], data: { titleKey: 'title.accounts' } },
  { path: 'change-password', loadComponent: () => import('./pages/change-password.component').then((m) => m.ChangePasswordComponent), canActivate: [signedInGuard], data: { titleKey: 'title.changePassword' } },
  { path: '', pathMatch: 'full', redirectTo: 'drones' },
  { path: '**', redirectTo: 'drones' }
];
