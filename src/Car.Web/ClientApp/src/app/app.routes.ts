import { Routes } from '@angular/router';
import { authenticatedGuard, anonymousGuard } from './core/auth.guard';

export const routes: Routes = [
  { path: 'login', canActivate: [anonymousGuard], loadComponent: () => import('./pages/login.component').then((module) => module.LoginComponent) },
  { path: 'dashboard', canActivate: [authenticatedGuard], loadComponent: () => import('./pages/dashboard.component').then((module) => module.DashboardComponent) },
  { path: 'cars', canActivate: [authenticatedGuard], loadComponent: () => import('./pages/car-list.component').then((module) => module.CarListComponent) },
  { path: 'cars/new', canActivate: [authenticatedGuard], loadComponent: () => import('./pages/new-car.component').then((module) => module.NewCarComponent) },
  { path: 'cars/:id', canActivate: [authenticatedGuard], loadComponent: () => import('./pages/car-detail.component').then((module) => module.CarDetailComponent) },
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  { path: '**', redirectTo: 'dashboard' },
];
