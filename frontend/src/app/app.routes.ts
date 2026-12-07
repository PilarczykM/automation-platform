import { Routes } from '@angular/router';

import { authGuard, guestGuard } from './auth';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'employees' },
  {
    path: 'login',
    title: 'Logowanie',
    loadComponent: () => import('./pages/login').then((m) => m.LoginPage),
    canActivate: [guestGuard],
  },
  {
    path: 'employees',
    title: 'Pracownicy',
    loadComponent: () => import('./pages/employees').then((m) => m.EmployeesPage),
    canActivate: [authGuard],
  },
  {
    path: 'realizations',
    title: 'Realizacje',
    loadComponent: () => import('./pages/realizations').then((m) => m.RealizationsPage),
    canActivate: [authGuard],
  },
  {
    path: 'imports',
    title: 'Importy',
    loadComponent: () => import('./pages/imports').then((m) => m.ImportsPage),
    canActivate: [authGuard],
  },
  {
    path: 'imports/:id',
    loadComponent: () => import('./pages/import-detail').then((m) => m.ImportDetailPage),
    canActivate: [authGuard],
  },
  {
    path: '**',
    title: 'Błąd',
    loadComponent: () => import('./pages/error-page').then((m) => m.ErrorPage),
    data: { message: 'Zasób nie istnieje.' },
  },
];
