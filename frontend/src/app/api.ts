import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';


export type Role = 'ADMIN' | 'VIEWER';

export interface User {
  login: string;
  role: Role;
}

export interface Employee {
  id: number;
  registryNumber: string;
  rcpCardNumber: string | null;
  firstName: string;
  lastName: string;
  active: boolean;
}

export interface Realization {
  id: number;
  employeeId: number;
  date: string;
  planFrom: string;
  planTo: string;
  actualFrom: string | null;
  actualTo: string | null;
  comment: string;
  employee?: Employee;
}

export type ImportKind = 'REALIZATIONS' | 'WORK_TIME';

export interface ImportRow {
  line: number;
  raw: string;
  status: string;
  message: string;
}

export interface Import {
  id: number;
  kind: ImportKind;
  fileName: string;
  userLogin: string;
  createdAt: string;
  summary: { total: number; ok: number; errors: number; skipped: number };
  rows?: ImportRow[];
}

export interface CreateEmployee {
  registryNumber: string;
  rcpCardNumber: string;
  firstName: string;
  lastName: string;
}

export interface CreateRealization {
  employeeId: number;
  date: string;
  dateFrom: string;
  dateTo: string;
  planFrom: string;
  planTo: string;
  actualFrom: string;
  actualTo: string;
  comment: string;
}

export interface EditRealization {
  planFrom: string;
  planTo: string;
  actualFrom: string;
  actualTo: string;
  comment: string;
}

export interface RealizationFilter {
  employeeId: string;
  from: string;
  to: string;
}

export interface ErrorDetail {
  code: string;
  message: string;
  field?: string;
}

export const HANDLED = Symbol('handled');

export function apiError(err: unknown): ErrorDetail | null {
  if (!(err instanceof HttpErrorResponse) || (err as unknown as Record<symbol, boolean>)[HANDLED]) {
    return null;
  }
  const detail = err.error?.error as ErrorDetail | undefined;
  if (detail && typeof detail.message === 'string') {
    return detail;
  }
  return { code: 'BLAD', message: `Wystąpił błąd (${err.status}).` };
}

@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  me(): Observable<User> {
    return this.http.get<User>('/api/auth/me');
  }

  login(login: string, password: string): Observable<User> {
    return this.http.post<User>('/api/auth/login', { login, password });
  }

  logout(): Observable<void> {
    return this.http.post<void>('/api/auth/logout', null);
  }

  employees(active?: string): Observable<Employee[]> {
    let params = new HttpParams();
    if (active !== undefined && active !== '') {
      params = params.set('active', active);
    }
    return this.http.get<Employee[]>('/api/employees', { params });
  }

  createEmployee(body: CreateEmployee): Observable<Employee> {
    return this.http.post<Employee>('/api/employees', body);
  }

  setEmployeeActive(id: number, active: boolean): Observable<Employee> {
    return this.http.post<Employee>(`/api/employees/${id}/${active ? 'activate' : 'deactivate'}`, null);
  }

  realizations(filter: RealizationFilter): Observable<Realization[]> {
    let params = new HttpParams();
    if (filter.employeeId !== '') params = params.set('employeeId', filter.employeeId);
    if (filter.from !== '') params = params.set('from', filter.from);
    if (filter.to !== '') params = params.set('to', filter.to);
    return this.http.get<Realization[]>('/api/realizations', { params });
  }

  createRealization(body: CreateRealization): Observable<Realization[]> {
    return this.http.post<Realization[]>('/api/realizations', body);
  }

  editRealization(id: number, body: EditRealization): Observable<Realization> {
    return this.http.patch<Realization>(`/api/realizations/${id}`, body);
  }

  imports(): Observable<Import[]> {
    return this.http.get<Import[]>('/api/imports');
  }

  importDetail(id: string): Observable<Import> {
    return this.http.get<Import>(`/api/imports/${encodeURIComponent(id)}`);
  }

  upload(kind: ImportKind, data: FormData): Observable<Import> {
    const path = kind === 'WORK_TIME' ? 'work-time' : 'realizations';
    return this.http.post<Import>(`/api/imports/${path}`, data);
  }
}
