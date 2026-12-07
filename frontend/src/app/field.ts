import { Component, input } from '@angular/core';
import { FieldTree, FormField } from '@angular/forms/signals';

@Component({
  selector: 'app-field',
  imports: [FormField],
  host: { class: 'field' },
  template: `
    <label [for]="inputId()">{{ label() }}</label>
    <input
      [id]="inputId()"
      [type]="type()"
      [formField]="field()"
      autocomplete="off"
      [attr.aria-invalid]="error() ? 'true' : null"
      [attr.aria-describedby]="error() ? inputId() + '-error' : null"
    />
    @if (error()) {
      <p [id]="inputId() + '-error'" class="field-error" role="alert">{{ error() }}</p>
    }
  `,
})
export class Field {
  readonly inputId = input.required<string>();
  readonly field = input.required<FieldTree<string>>();
  readonly label = input.required<string>();
  readonly type = input('text');
  readonly error = input('');
}
