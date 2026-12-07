import { Component, computed, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { form } from '@angular/forms/signals';
import { ActivatedRoute, Router } from '@angular/router';
import { Observable, catchError, of, throwError } from 'rxjs';

import { Api, CreateEmployee, Employee, apiError } from '../api';
import { Auth } from '../auth';
import { Field } from '../field';
import { FormError, NO_ERROR } from '../form-error';
import { latestValue } from '../latest-value';
import { Messages } from '../messages';

const EMPLOYEE_FIELDS = ['registryNumber', 'rcpCardNumber', 'firstName', 'lastName'];

const EMPTY_EMPLOYEE: CreateEmployee = { registryNumber: '', rcpCardNumber: '', firstName: '', lastName: '' };

@Component({
  selector: 'app-employees-page',
  imports: [Field],
  template: `
    <h1>Pracownicy</h1>
    @if (auth.canWrite()) {
      <section id="employee-form" class="card" aria-labelledby="employee-form-heading">
        <h2 id="employee-form-heading">Dodaj pracownika</h2>
        <form (submit)="create($event)">
          <div class="grid">
            <app-field inputId="employee-registryNumber" label="Numer ewidencyjny" [field]="employeeForm.registryNumber" [error]="formError().for('registryNumber')" />
            <app-field inputId="employee-rcpCardNumber" label="Numer karty RCP" [field]="employeeForm.rcpCardNumber" [error]="formError().for('rcpCardNumber')" />
            <app-field inputId="employee-firstName" label="Imię" [field]="employeeForm.firstName" [error]="formError().for('firstName')" />
            <app-field inputId="employee-lastName" label="Nazwisko" [field]="employeeForm.lastName" [error]="formError().for('lastName')" />
          </div>
          @if (formError().general()) {
            <p class="form-error" role="alert">{{ formError().general() }}</p>
          }
          <button type="submit">Dodaj pracownika</button>
        </form>
      </section>
    }
    <section aria-labelledby="employees-list-heading">
      <h2 id="employees-list-heading">Lista pracowników</h2>
      <form id="employees-filter" class="filters" (submit)="$event.preventDefault()">
        <div class="field">
          <label for="filter-active">Status</label>
          <select id="filter-active" name="active" (change)="changeFilter($event)">
            <option value="" [selected]="filter() === ''">Wszyscy</option>
            <option value="true" [selected]="filter() === 'true'">Aktywni</option>
            <option value="false" [selected]="filter() === 'false'">Nieaktywni</option>
          </select>
        </div>
      </form>
      @if (employees(); as list) {
        <div id="employees-table">
          <table>
            <thead>
              <tr>
                <th scope="col">Numer ewidencyjny</th>
                <th scope="col">Numer karty RCP</th>
                <th scope="col">Imię</th>
                <th scope="col">Nazwisko</th>
                <th scope="col">Status</th>
                @if (auth.canWrite()) {
                  <th scope="col">Akcje</th>
                }
              </tr>
            </thead>
            <tbody id="employees-body">
              @for (e of list; track e.id) {
                <tr [id]="'employee-' + e.id" [attr.data-testid]="'employee-row-' + e.registryNumber">
                  <td>{{ e.registryNumber }}</td>
                  <td>{{ e.rcpCardNumber ?? '' }}</td>
                  <td>{{ e.firstName }}</td>
                  <td>{{ e.lastName }}</td>
                  <td data-testid="employee-status">{{ e.active ? 'Aktywny' : 'Nieaktywny' }}</td>
                  @if (auth.canWrite()) {
                    <td>
                      @if (e.active) {
                        <button type="button" class="secondary" [attr.aria-label]="'Dezaktywuj ' + e.registryNumber" (click)="setActive(e, false)">Dezaktywuj</button>
                      } @else {
                        <button type="button" class="secondary" [attr.aria-label]="'Aktywuj ' + e.registryNumber" (click)="setActive(e, true)">Aktywuj</button>
                      }
                    </td>
                  }
                </tr>
              } @empty {
                <tr class="empty"><td colspan="6">Brak pracowników.</td></tr>
              }
            </tbody>
          </table>
        </div>
      }
    </section>
  `,
})
export class EmployeesPage {
  protected readonly auth = inject(Auth);
  private readonly api = inject(Api);
  private readonly messages = inject(Messages);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  private readonly query = toSignal(this.route.queryParamMap, { requireSync: true });
  protected readonly filter = computed(() => this.query().get('active') ?? '');

  private readonly list = rxResource({
    params: () => this.filter(),
    stream: ({ params }) => this.api.employees(params).pipe(catchError((err: unknown) => this.listFailed(err))),
  });
  protected readonly employees = latestValue(this.list);

  private readonly draft = signal(EMPTY_EMPLOYEE);
  protected readonly employeeForm = form(this.draft);
  protected readonly formError = signal<FormError>(NO_ERROR);

  private listFailed(err: unknown): Observable<Employee[]> {
    const d = apiError(err);
    if (!d) return throwError(() => err);
    this.messages.alert(d.field === 'active' ? 'Nieznana wartość filtra statusu.' : d.message);
    return of([]);
  }

  protected changeFilter(event: Event): void {
    const active = (event.target as HTMLSelectElement).value;
    void this.router.navigate([], { relativeTo: this.route, queryParams: { active } });
  }

  protected create(event: Event): void {
    event.preventDefault();
    this.api.createEmployee(this.draft()).subscribe({
      next: (e) => {
        this.formError.set(NO_ERROR);
        this.draft.set(EMPTY_EMPLOYEE);
        this.messages.status(`Dodano pracownika ${e.registryNumber}.`);
        this.list.reload();
      },
      error: (err: unknown) => {
        const d = apiError(err);
        if (!d) return;
        this.messages.clear();
        this.formError.set(new FormError(d, EMPLOYEE_FIELDS));
      },
    });
  }

  protected setActive(e: Employee, active: boolean): void {
    this.api.setEmployeeActive(e.id, active).subscribe({
      next: (updated) => {
        this.employees.update((list) => list?.map((x) => (x.id === updated.id ? updated : x)) ?? null);
        this.messages.status(`${active ? 'Aktywowano' : 'Dezaktywowano'} pracownika ${updated.registryNumber}.`);
      },
      error: (err: unknown) => {
        const d = apiError(err);
        if (d) this.messages.alert(d.message);
      },
    });
  }
}
