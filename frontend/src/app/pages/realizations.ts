import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { FormField, form } from '@angular/forms/signals';
import { ActivatedRoute, Router } from '@angular/router';
import { Observable, catchError, of, throwError } from 'rxjs';

import { Api, EditRealization, Employee, ErrorDetail, Realization, RealizationFilter, apiError } from '../api';
import { Auth } from '../auth';
import { Field } from '../field';
import { FormError, NO_ERROR } from '../form-error';
import { latestValue } from '../latest-value';
import { Messages } from '../messages';

const REALIZATION_FIELDS = ['employeeId', 'date', 'dateFrom', 'dateTo', 'planFrom', 'planTo', 'actualFrom', 'actualTo', 'comment'];
const EDIT_FIELDS = ['planFrom', 'planTo', 'actualFrom', 'actualTo', 'comment'] as const;

type EditField = (typeof EDIT_FIELDS)[number];

interface RealizationDraft {
  employeeId: string;
  date: string;
  dateFrom: string;
  dateTo: string;
  planFrom: string;
  planTo: string;
  actualFrom: string;
  actualTo: string;
  comment: string;
}

interface ListRequest {
  filter: RealizationFilter;
  showFilterError: boolean;
}

const NO_FILTER: RealizationFilter = { employeeId: '', from: '', to: '' };

const EMPTY_DRAFT: RealizationDraft = {
  employeeId: '',
  date: '',
  dateFrom: '',
  dateTo: '',
  planFrom: '',
  planTo: '',
  actualFrom: '',
  actualTo: '',
  comment: '',
};

interface EditState {
  values: EditRealization;
  error: FormError;
}

const EDIT_LABELS: Record<EditField, string> = {
  planFrom: 'Plan od',
  planTo: 'Plan do',
  actualFrom: 'Realizacja od',
  actualTo: 'Realizacja do',
  comment: 'Komentarz',
};

export function employeeLabel(e: Employee | undefined): string {
  if (!e) return '';
  return `${e.registryNumber} – ${e.firstName} ${e.lastName}${e.active ? '' : ' (nieaktywny)'}`;
}

function rowLabel(r: Realization): string {
  return `${r.date} ${r.employee?.registryNumber ?? ''}`;
}

function sameFilter(a: RealizationFilter, b: RealizationFilter): boolean {
  return a.employeeId === b.employeeId && a.from === b.from && a.to === b.to;
}

function toEmployeeId(value: string): number {
  const parsed = /^[+-]?[0-9]+$/.test(value) ? Number(value) : 0;
  return Number.isSafeInteger(parsed) ? parsed : 0;
}

function filterMessage(d: ErrorDetail): string {
  if (d.field === 'employeeId' && d.code === 'NIEPOPRAWNE_ZADANIE') return 'Nieznany pracownik w filtrze.';
  return d.message;
}

@Component({
  selector: 'app-realizations-page',
  imports: [Field, FormField],
  template: `
    <h1>Realizacje</h1>
    @if (auth.canWrite()) {
      <section id="realization-form" class="card" aria-labelledby="realization-form-heading">
        <h2 id="realization-form-heading">Dodaj realizację</h2>
        <form (submit)="create($event)">
          <div class="grid">
            <div class="field">
              <label for="realization-employeeId">Pracownik</label>
              <select
                id="realization-employeeId"
                [formField]="realizationForm.employeeId"
                [attr.aria-invalid]="formError().for('employeeId') ? 'true' : null"
                [attr.aria-describedby]="formError().for('employeeId') ? 'realization-employeeId-error' : null"
              >
                <option value="">— wybierz —</option>
                @for (e of employees.value(); track e.id) {
                  <option [value]="'' + e.id">{{ label(e) }}</option>
                }
              </select>
              @if (formError().for('employeeId')) {
                <p id="realization-employeeId-error" class="field-error" role="alert">{{ formError().for('employeeId') }}</p>
              }
            </div>
            <app-field inputId="realization-date" [field]="realizationForm.date" label="Data" type="date" [error]="formError().for('date')" />
          </div>
          <p class="hint">Aby dodać realizacje na wiele dni, zostaw pole „Data” puste i podaj zakres (najwyżej 31 dni).</p>
          <div class="grid">
            <app-field inputId="realization-dateFrom" [field]="realizationForm.dateFrom" label="Data od" type="date" [error]="formError().for('dateFrom')" />
            <app-field inputId="realization-dateTo" [field]="realizationForm.dateTo" label="Data do" type="date" [error]="formError().for('dateTo')" />
          </div>
          <div class="grid">
            <app-field inputId="realization-planFrom" [field]="realizationForm.planFrom" label="Plan od" [error]="formError().for('planFrom')" />
            <app-field inputId="realization-planTo" [field]="realizationForm.planTo" label="Plan do" [error]="formError().for('planTo')" />
            <app-field inputId="realization-actualFrom" [field]="realizationForm.actualFrom" label="Realizacja od" [error]="formError().for('actualFrom')" />
            <app-field inputId="realization-actualTo" [field]="realizationForm.actualTo" label="Realizacja do" [error]="formError().for('actualTo')" />
          </div>
          <app-field inputId="realization-comment" [field]="realizationForm.comment" label="Komentarz" [error]="formError().for('comment')" />
          @if (formError().general()) {
            <p class="form-error" role="alert">{{ formError().general() }}</p>
          }
          <button type="submit">Dodaj realizację</button>
        </form>
      </section>
    }
    <section aria-labelledby="realizations-list-heading">
      <h2 id="realizations-list-heading">Lista realizacji</h2>
      <form id="realizations-filter" class="filters" (submit)="applyFilter($event)">
        <div class="field">
          <label for="filter-employeeId">Filtr: pracownik</label>
          <select id="filter-employeeId" name="employeeId">
            <option value="" [selected]="filter().employeeId === ''">Wszyscy</option>
            @for (e of employees.value(); track e.id) {
              <option [value]="'' + e.id" [selected]="filter().employeeId === '' + e.id">{{ label(e) }}</option>
            }
          </select>
        </div>
        <div class="field">
          <label for="filter-from">Filtr: data od</label>
          <input id="filter-from" name="from" type="date" [value]="filter().from" />
        </div>
        <div class="field">
          <label for="filter-to">Filtr: data do</label>
          <input id="filter-to" name="to" type="date" [value]="filter().to" />
        </div>
        <button type="submit" class="secondary">Filtruj</button>
      </form>
      @if (items(); as list) {
        <div id="realizations-table">
          <table>
            <thead>
              <tr>
                <th scope="col">Data</th>
                <th scope="col">Pracownik</th>
                <th scope="col">Plan od</th>
                <th scope="col">Plan do</th>
                <th scope="col">Realizacja od</th>
                <th scope="col">Realizacja do</th>
                <th scope="col">Komentarz</th>
                @if (auth.canWrite()) {
                  <th scope="col">Akcje</th>
                }
              </tr>
            </thead>
            <tbody id="realizations-body">
              @for (r of list; track r.id) {
                @if (editing()[r.id]; as st) {
                  <tr [id]="'realization-' + r.id" [attr.data-testid]="'realization-row-' + r.id" class="editing">
                    <td>{{ r.date }}</td>
                    <td>{{ label(r.employee) }}</td>
                    @for (f of editFields; track f) {
                      <td>
                        <label [for]="'edit-' + r.id + '-' + f" class="visually-hidden">{{ editLabels[f] }}</label>
                        <input
                          [id]="'edit-' + r.id + '-' + f"
                          [name]="f"
                          type="text"
                          size="6"
                          [value]="st.values[f]"
                          (input)="editInput(r.id, f, $event)"
                          [attr.aria-invalid]="st.error.for(f) ? 'true' : null"
                          [attr.aria-describedby]="st.error.for(f) ? 'edit-' + r.id + '-' + f + '-error' : null"
                        />
                        @if (st.error.for(f)) {
                          <p [id]="'edit-' + r.id + '-' + f + '-error'" class="field-error" role="alert">{{ st.error.for(f) }}</p>
                        }
                      </td>
                    }
                    <td>
                      @if (st.error.general()) {
                        <p class="form-error" role="alert">{{ st.error.general() }}</p>
                      }
                      <button type="button" (click)="save(r)">Zapisz</button>
                      <button type="button" class="secondary" (click)="cancel(r.id)">Anuluj</button>
                    </td>
                  </tr>
                } @else {
                  <tr [id]="'realization-' + r.id" [attr.data-testid]="'realization-row-' + r.id">
                    <td>{{ r.date }}</td>
                    <td>{{ label(r.employee) }}</td>
                    <td data-testid="plan-from">{{ r.planFrom }}</td>
                    <td data-testid="plan-to">{{ r.planTo }}</td>
                    <td data-testid="actual-from">{{ r.actualFrom ?? '' }}</td>
                    <td data-testid="actual-to">{{ r.actualTo ?? '' }}</td>
                    <td data-testid="comment">{{ r.comment }}</td>
                    @if (auth.canWrite()) {
                      <td>
                        @if (r.employee?.active) {
                          <button type="button" class="secondary" [attr.aria-label]="'Edytuj realizację ' + rowLabel(r)" (click)="edit(r)">Edytuj</button>
                        } @else {
                          <button
                            type="button"
                            class="secondary"
                            disabled
                            title="Pracownik nieaktywny – realizację można tylko przeglądać"
                            [attr.aria-label]="'Edytuj realizację ' + rowLabel(r)"
                          >
                            Edytuj
                          </button>
                        }
                      </td>
                    }
                  </tr>
                }
              } @empty {
                <tr class="empty"><td colspan="8">Brak realizacji.</td></tr>
              }
            </tbody>
          </table>
        </div>
      }
    </section>
  `,
})
export class RealizationsPage {
  protected readonly auth = inject(Auth);
  private readonly api = inject(Api);
  private readonly messages = inject(Messages);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly editFields = EDIT_FIELDS;
  protected readonly editLabels = EDIT_LABELS;
  protected readonly label = employeeLabel;
  protected readonly rowLabel = rowLabel;

  protected readonly employees = rxResource({
    stream: () => this.api.employees().pipe(catchError(() => of([]))),
    defaultValue: [],
  });

  private readonly query = toSignal(this.route.queryParamMap, { requireSync: true });
  protected readonly filter = computed<RealizationFilter>(
    () => {
      const q = this.query();
      return { employeeId: q.get('employeeId') ?? '', from: q.get('from') ?? '', to: q.get('to') ?? '' };
    },
    { equal: sameFilter },
  );

  private readonly request = linkedSignal<ListRequest>(() => ({ filter: this.filter(), showFilterError: true }));
  private readonly list = rxResource({
    params: () => this.request(),
    stream: ({ params }) => this.api.realizations(params.filter).pipe(catchError((err: unknown) => this.listFailed(err, params))),
  });
  private readonly loaded = computed(() => (this.list.hasValue() ? this.list.value() : undefined));
  protected readonly items = latestValue(this.list);
  protected readonly editing = linkedSignal<Realization[] | undefined, Record<number, EditState>>({
    source: this.loaded,
    computation: (next, previous) => (next === undefined ? (previous?.value ?? {}) : {}),
  });

  private readonly draft = signal(EMPTY_DRAFT);
  protected readonly realizationForm = form(this.draft);
  protected readonly formError = signal<FormError>(NO_ERROR);

  private listFailed(err: unknown, request: ListRequest): Observable<Realization[]> {
    const d = apiError(err);
    if (!d) return throwError(() => err);
    if (!request.showFilterError) return this.api.realizations(NO_FILTER);
    this.messages.alert(filterMessage(d));
    return of([]);
  }

  protected applyFilter(event: Event): void {
    event.preventDefault();
    this.messages.clear();
    const data = new FormData(event.target as HTMLFormElement);
    const next: RealizationFilter = {
      employeeId: String(data.get('employeeId') ?? ''),
      from: String(data.get('from') ?? ''),
      to: String(data.get('to') ?? ''),
    };
    if (sameFilter(this.filter(), next)) {
      this.request.set({ filter: next, showFilterError: true });
      return;
    }
    void this.router.navigate([], { relativeTo: this.route, queryParams: { ...next } });
  }

  protected create(event: Event): void {
    event.preventDefault();
    const { employeeId, ...rest } = this.draft();
    this.api.createRealization({ employeeId: toEmployeeId(employeeId), ...rest }).subscribe({
      next: (created) => {
        this.formError.set(NO_ERROR);
        this.draft.set({ ...EMPTY_DRAFT, employeeId });
        this.messages.status(`Dodano ${created.length} realizacji.`);
        this.request.set({ filter: this.filter(), showFilterError: false });
      },
      error: (err: unknown) => {
        const d = apiError(err);
        if (!d) return;
        this.messages.clear();
        this.formError.set(new FormError(d, REALIZATION_FIELDS));
      },
    });
  }

  protected edit(r: Realization): void {
    this.editing.update((m) => ({
      ...m,
      [r.id]: {
        values: {
          planFrom: r.planFrom,
          planTo: r.planTo,
          actualFrom: r.actualFrom ?? '',
          actualTo: r.actualTo ?? '',
          comment: r.comment,
        },
        error: NO_ERROR,
      },
    }));
  }

  protected editInput(id: number, field: EditField, event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.editing.update((m) => {
      const st = m[id];
      return st ? { ...m, [id]: { ...st, values: { ...st.values, [field]: value } } } : m;
    });
  }

  protected cancel(id: number): void {
    this.editing.update((m) => {
      const { [id]: _, ...rest } = m;
      return rest;
    });
  }

  protected save(r: Realization): void {
    const st = this.editing()[r.id];
    if (!st) return;
    this.api.editRealization(r.id, st.values).subscribe({
      next: (updated) => {
        this.items.update((list) => list?.map((x) => (x.id === updated.id ? updated : x)) ?? null);
        this.cancel(r.id);
        this.messages.status(`Zapisano realizację ${rowLabel(updated)}.`);
      },
      error: (err: unknown) => {
        const d = apiError(err);
        if (!d) return;
        this.messages.clear();
        this.editing.update((m) => ({ ...m, [r.id]: { values: st.values, error: new FormError(d, [...EDIT_FIELDS]) } }));
      },
    });
  }
}
