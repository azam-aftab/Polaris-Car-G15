import { Routes } from '@angular/router';
import { authGuard } from './guards/auth.guard';
import { roleGuard } from './guards/role.guard';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./pages/login.component').then((module) => module.LoginComponent)
  },
  {
    path: 'signup',
    loadComponent: () => import('./pages/signup.component').then((module) => module.SignupComponent)
  },
  {
    path: 'access-denied',
    loadComponent: () => import('./pages/access-denied.component').then((module) => module.AccessDeniedComponent)
  },
  {
    path: '',
    canActivate: [authGuard],
    children: [
      {
        path: 'dashboard',
        loadComponent: () => import('./pages/dashboard.component').then((module) => module.DashboardComponent)
      },
      {
        path: 'cars/new',
        canActivate: [roleGuard],
        data: { roles: ['CarInitiator'] },
        loadComponent: () => import('./pages/create-car.component').then((module) => module.CreateCarComponent)
      },
      {
        path: 'cars/:id',
        loadComponent: () => import('./pages/car-detail.component').then((module) => module.CarDetailComponent)
      },
      {
        path: 'cars',
        loadComponent: () => import('./pages/car-list.component').then((module) => module.CarListComponent)
      },
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'dashboard'
      }
    ]
  },
  {
    path: '**',
    redirectTo: 'dashboard'
  }
];
