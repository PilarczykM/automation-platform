import { Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Observable, catchError, throwError } from 'rxjs';

import { Api, Import, ImportKind, apiError } from '../api';
import { Auth } from '../auth';
import { FormError, NO_ERROR } from '../form-error';
import { ImportRows, ImportSummary, formatDateTime, kindLabel } from '../import-view';
import { latestValue } from '../latest-value';
import { Messages } from '../messages';

interface ImportForm {
  kind: ImportKind;
  id: string;
  heading: string;
  label: string;
  button: string;
  columns: string;
}

const FORMS: ImportForm[] = [
  {
    kind: 'REALIZATIONS',
    id: 'import-realizations-form',
    heading: 'Import realizacji',
    label: 'Plik CSV z realizacjami',
    button: 'Importuj realizacje',
    columns: 'NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ',
  },
  {
    kind: 'WORK_TIME',
    id: 'import-work-time-form',
    heading: 'Import czasu pracy',
    label: 'Plik CSV z czasem pracy',
    button: 'Importuj czas pracy',
    columns: 'NUMER_KARTY_RCP;DATA;WEJSCIE;WYJSCIE',
  },
];

@Component({
  selector: 'app-imports-page',
  imports: [RouterLink, ImportSummary, ImportRows],
  template: `
    <h1>Importy</h1>
    @if (auth.canWrite()) {
      <div class="grid two">
        @for (f of forms; track f.id) {
          <section [id]="f.id" class="card" [attr.aria-labelledby]="f.id + '-heading'">
            <h2 [id]="f.id + '-heading'">{{ f.heading }}</h2>
            <form (submit)="upload(f, $event)">
              <div class="field">
                <label [for]="f.id + '-file'">{{ f.label }}</label>
                <input
                  [id]="f.id + '-file'"
                  name="file"
                  type="file"
                  accept=".csv,text/csv"
                  [attr.aria-invalid]="errorFor(f).for('file') ? 'true' : null"
                  [attr.aria-describedby]="errorFor(f).for('file') ? f.id + '-file-error' : null"
                />
                @if (errorFor(f).for('file')) {
                  <p [id]="f.id + '-file-error'" class="field-error" role="alert">{{ errorFor(f).for('file') }}</p>
                }
              </div>
              <p class="hint">Kolumny: <code>{{ f.columns }}</code></p>
              @if (errorFor(f).general()) {
                <p class="form-error" role="alert">{{ errorFor(f).general() }}</p>
              }
              <button type="submit">{{ f.button }}</button>
            </form>
          </section>
        }
      </div>
      <div id="import-result">
        @if (result(); as imp) {
          <section class="card" [attr.aria-labelledby]="'import-result-heading-' + imp.id">
            <h2 [id]="'import-result-heading-' + imp.id">Wynik importu: {{ imp.fileName }}</h2>
            <app-import-summary [imp]="imp" />
            <app-import-rows [imp]="imp" />
          </section>
        }
      </div>
    }
    <section aria-labelledby="imports-history-heading">
      <h2 id="imports-history-heading">Historia importów</h2>
      @if (history(); as list) {
        <div id="imports-history">
          <table>
            <thead>
              <tr>
                <th scope="col">Data</th>
                <th scope="col">Plik</th>
                <th scope="col">Rodzaj</th>
                <th scope="col">Użytkownik</th>
                <th scope="col">OK</th>
                <th scope="col">Błędne</th>
                <th scope="col">Pominięte</th>
                <th scope="col">Szczegóły</th>
              </tr>
            </thead>
            <tbody>
              @for (imp of list; track imp.id) {
                <tr [attr.data-testid]="'import-' + imp.id">
                  <td>{{ formatDateTime(imp.createdAt) }}</td>
                  <td>{{ imp.fileName }}</td>
                  <td>{{ kindLabel(imp.kind) }}</td>
                  <td>{{ imp.userLogin }}</td>
                  <td data-testid="import-ok">{{ imp.summary.ok }}</td>
                  <td data-testid="import-errors">{{ imp.summary.errors }}</td>
                  <td data-testid="import-skipped">{{ imp.summary.skipped }}</td>
                  <td><a [routerLink]="'/imports/' + imp.id" [attr.aria-label]="'Szczegóły importu ' + imp.fileName">Szczegóły</a></td>
                </tr>
              }
            </tbody>
          </table>
          @if (list.length === 0) {
            <p class="empty">Brak importów.</p>
          }
        </div>
      }
    </section>
  `,
})
export class ImportsPage {
  protected readonly auth = inject(Auth);
  private readonly api = inject(Api);
  private readonly messages = inject(Messages);

  protected readonly forms = FORMS;
  protected readonly kindLabel = kindLabel;
  protected readonly formatDateTime = formatDateTime;

  private readonly historyList = rxResource({
    stream: () => this.api.imports().pipe(catchError((err: unknown) => this.historyFailed(err))),
  });
  protected readonly history = latestValue(this.historyList);
  protected readonly result = signal<Import | null>(null);
  protected readonly errors = signal<Partial<Record<ImportKind, FormError>>>({});

  protected errorFor(f: ImportForm): FormError {
    return this.errors()[f.kind] ?? NO_ERROR;
  }

  private setError(kind: ImportKind, e: FormError): void {
    this.errors.update((m) => ({ ...m, [kind]: e }));
  }

  private historyFailed(err: unknown): Observable<never> {
    const d = apiError(err);
    if (d) this.messages.alert(d.message);
    return throwError(() => err);
  }

  protected upload(f: ImportForm, event: Event): void {
    event.preventDefault();
    const form = event.target as HTMLFormElement;
    this.api.upload(f.kind, new FormData(form)).subscribe({
      next: (imp) => {
        this.setError(f.kind, NO_ERROR);
        this.result.set(imp);
        this.messages.status(
          `Zaimportowano plik ${imp.fileName}: OK ${imp.summary.ok}, błędne ${imp.summary.errors}, pominięte ${imp.summary.skipped}.`,
        );
        this.historyList.reload();
      },
      error: (err: unknown) => {
        const d = apiError(err);
        if (!d) return;
        this.messages.clear();
        form.reset();
        this.setError(f.kind, new FormError(d, ['file']));
      },
    });
  }
}
