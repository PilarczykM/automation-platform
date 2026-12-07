import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';

import { Api, User } from './api';

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly api = inject(Api);
  private loaded: Promise<User | null> | null = null;

  readonly user = signal<User | null>(null);
  readonly canWrite = computed(() => this.user()?.role === 'ADMIN');

  ensureLoaded(): Promise<User | null> {
    if (!this.loaded) {
      this.loaded = firstValueFrom(this.api.me()).then(
        (u) => {
          this.user.set(u);
          return u;
        },
        () => {
          this.user.set(null);
          return null;
        },
      );
    }
    return this.loaded;
  }

  setUser(u: User | null): void {
    this.user.set(u);
    this.loaded = Promise.resolve(u);
  }
}

export const authGuard: CanActivateFn = async () => {
  const auth = inject(Auth);
  const router = inject(Router);
  const u = await auth.ensureLoaded();
  return u ? true : router.parseUrl('/login');
};

export const guestGuard: CanActivateFn = async () => {
  const auth = inject(Auth);
  const router = inject(Router);
  const u = await auth.ensureLoaded();
  return u ? router.parseUrl('/employees') : true;
};

export function isUnauthorized(err: unknown): boolean {
  return err instanceof HttpErrorResponse && err.status === 401;
}
