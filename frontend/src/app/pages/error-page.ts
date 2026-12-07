import { Component, inject, input } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';

@Component({
  selector: 'app-error-view',
  imports: [RouterLink],
  template: `
    <h1>{{ heading() }}</h1>
    <div role="alert" class="message error">{{ message() }}</div>
    <p><a routerLink="/employees">Wróć do listy pracowników</a></p>
  `,
})
export class ErrorView {
  readonly heading = input.required<string>();
  readonly message = input.required<string>();
}

@Component({
  selector: 'app-error-page',
  imports: [ErrorView],
  template: `<app-error-view heading="Błąd" [message]="message" />`,
})
export class ErrorPage {
  protected readonly message: string = inject(ActivatedRoute).snapshot.data['message'] ?? '';
}
