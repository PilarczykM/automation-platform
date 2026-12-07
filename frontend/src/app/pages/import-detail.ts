import { Component, computed, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, map, tap, throwError } from 'rxjs';

import { Api, apiError } from '../api';
import { ImportRows, ImportSummary } from '../import-view';
import { pageTitle } from '../title-strategy';
import { ErrorView } from './error-page';

@Component({
  selector: 'app-import-detail-page',
  imports: [RouterLink, ImportSummary, ImportRows, ErrorView],
  template: `
    @if (imp(); as imp) {
      <h1>Import: {{ imp.fileName }}</h1>
      <p><a routerLink="/imports">← Wróć do historii importów</a></p>
      <app-import-summary [imp]="imp" />
      <app-import-rows [imp]="imp" />
    } @else if (notFound()) {
      <app-error-view heading="Import nie istnieje" [message]="notFound()" />
    }
  `,
})
export class ImportDetailPage {
  private readonly api = inject(Api);
  private readonly title = inject(Title);

  private readonly id = toSignal(inject(ActivatedRoute).paramMap.pipe(map((p) => p.get('id') ?? '')), { requireSync: true });
  protected readonly notFound = signal('');

  private readonly detail = rxResource({
    params: () => this.id(),
    stream: ({ params }) =>
      this.api.importDetail(params).pipe(
        tap((imp) => this.title.setTitle(pageTitle(`Import ${imp.fileName}`))),
        catchError((err: unknown) => {
          const d = apiError(err);
          if (d) {
            this.title.setTitle(pageTitle(d.code === 'NIE_ZNALEZIONO' ? 'Import nie istnieje' : 'Błąd'));
            this.notFound.set(d.message);
          }
          return throwError(() => err);
        }),
      ),
  });
  protected readonly imp = computed(() => (this.detail.hasValue() ? this.detail.value() : null) ?? null);
}
