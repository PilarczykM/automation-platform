import { Component, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';

import { Api } from './api';
import { Auth } from './auth';
import { Messages } from './messages';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <header class="topbar">
      <span class="brand">Ewidencja czasu pracy</span>
      @if (auth.user(); as user) {
        <nav aria-label="Główna nawigacja">
          <a routerLink="/employees" routerLinkActive ariaCurrentWhenActive="page">Pracownicy</a>
          <a routerLink="/realizations" routerLinkActive ariaCurrentWhenActive="page">Realizacje</a>
          <a routerLink="/imports" routerLinkActive ariaCurrentWhenActive="page">Importy</a>
        </nav>
        <div class="user">
          <span data-testid="current-user">{{ user.login }} ({{ user.role }})</span>
          <form method="post" action="/logout" (submit)="logout($event)">
            <button type="submit" class="secondary">Wyloguj</button>
          </form>
        </div>
      }
    </header>
    <div id="messages" class="messages">
      @if (messages.current(); as m) {
        @if (m.kind === 'status') {
          <div role="status" class="message success">{{ m.text }}</div>
        } @else {
          <div role="alert" class="message error">{{ m.text }}</div>
        }
      }
    </div>
    <main>
      <router-outlet />
    </main>
  `,
})
export class App {
  protected readonly auth = inject(Auth);
  protected readonly messages = inject(Messages);
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private lastPath: string | null = null;

  constructor() {
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      takeUntilDestroyed(),
    ).subscribe((e) => {
      const path = this.router.parseUrl(e.urlAfterRedirects).root.toString();
      if (this.lastPath !== null && path !== this.lastPath) {
        this.messages.clear();
      }
      this.lastPath = path;
    });
  }

  protected logout(event: Event): void {
    event.preventDefault();
    this.messages.clear();
    this.api.logout().subscribe({
      next: () => {
        this.auth.setUser(null);
        void this.router.navigateByUrl('/login');
      },
    });
  }
}
