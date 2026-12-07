import { ErrorDetail } from './api';

export class FormError {
  constructor(
    private readonly detail: ErrorDetail | null,
    private readonly fields: readonly string[],
  ) {}

  for(field: string): string {
    if (!this.detail || (this.detail.field ?? '') !== field) return '';
    return this.detail.message;
  }

  general(): string {
    if (!this.detail || this.fields.includes(this.detail.field ?? '')) return '';
    return this.detail.message;
  }
}

export const NO_ERROR = new FormError(null, []);
