import { Component, input } from '@angular/core';

import { Import, ImportKind } from './api';

export function kindLabel(k: ImportKind): string {
  return k === 'WORK_TIME' ? 'Czas pracy' : 'Realizacje';
}

const pad = (n: number) => String(n).padStart(2, '0');

export function formatDateTime(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}:${pad(d.getSeconds())}`;
}

@Component({
  selector: 'app-import-summary',
  template: `
    <dl class="summary">
      <dt>Rodzaj</dt>
      <dd>{{ kindLabel(imp().kind) }}</dd>
      <dt>Użytkownik</dt>
      <dd>{{ imp().userLogin }}</dd>
      <dt>Data</dt>
      <dd>{{ formatDateTime(imp().createdAt) }}</dd>
      <dt>Wiersze OK</dt>
      <dd data-testid="summary-ok">{{ imp().summary.ok }}</dd>
      <dt>Wiersze błędne</dt>
      <dd data-testid="summary-errors">{{ imp().summary.errors }}</dd>
      <dt>Wiersze pominięte</dt>
      <dd data-testid="summary-skipped">{{ imp().summary.skipped }}</dd>
    </dl>
  `,
})
export class ImportSummary {
  readonly imp = input.required<Import>();
  protected readonly kindLabel = kindLabel;
  protected readonly formatDateTime = formatDateTime;
}

@Component({
  selector: 'app-import-rows',
  template: `
    <table>
      <thead>
        <tr>
          <th scope="col">Linia</th>
          <th scope="col">Zawartość</th>
          <th scope="col">Status</th>
          <th scope="col">Komunikat</th>
        </tr>
      </thead>
      <tbody>
        @for (row of imp().rows ?? []; track row.line) {
          <tr [attr.data-testid]="'import-row-' + row.line">
            <td>{{ row.line }}</td>
            <td><code>{{ row.raw }}</code></td>
            <td [attr.data-testid]="'import-row-status-' + row.line" [class]="'status status-' + row.status">{{ row.status }}</td>
            <td>{{ row.message }}</td>
          </tr>
        }
      </tbody>
    </table>
    @if (!imp().rows?.length) {
      <p class="empty">Plik nie zawierał wierszy danych.</p>
    }
  `,
})
export class ImportRows {
  readonly imp = input.required<Import>();
}
