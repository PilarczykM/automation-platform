import { Component, inject, signal } from '@angular/core';
import { FormField, form, required } from '@angular/forms/signals';
import { Router } from '@angular/router';

import { Api, apiError } from '../api';
import { Auth } from '../auth';
import { Messages } from '../messages';

@Component({
  selector: 'app-login-page',
  imports: [FormField],
  template: `
    <div class="login">
      <h1>Logowanie</h1>
      <form method="post" action="/login" class="card narrow" (submit)="submit($event)">
        <div class="field">
          <label for="login">Login</label>
          <input id="login" type="text" autocomplete="username" [formField]="loginForm.login" />
        </div>
        <div class="field">
          <label for="password">Hasło</label>
          <input id="password" type="password" autocomplete="current-password" [formField]="loginForm.password" />
        </div>
        @if (error()) {
          <p class="form-error" role="alert">{{ error() }}</p>
        }
        <button type="submit">Zaloguj</button>
      </form>
    </div>
  `,
})
export class LoginPage {
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  private readonly messages = inject(Messages);
  private readonly router = inject(Router);

  private readonly credentials = signal({ login: '', password: '' });
  protected readonly loginForm = form(this.credentials, (c) => {
    required(c.login);
    required(c.password);
  });
  protected readonly error = signal('');

  protected submit(event: Event): void {
    event.preventDefault();
    this.messages.clear();
    const { login, password } = this.credentials();
    this.api.login(login, password).subscribe({
      next: (u) => {
        this.auth.setUser(u);
        void this.router.navigateByUrl('/employees');
      },
      error: (err: unknown) => {
        const d = apiError(err);
        if (!d) return;
        this.error.set(d.message);
        this.credentials.update((c) => ({ ...c, password: '' }));
      },
    });
  }
}
