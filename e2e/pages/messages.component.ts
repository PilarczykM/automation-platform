import { type Locator, type Page } from '@playwright/test';

// Obszar komunikatów jest w układzie każdej strony – to komponent, a nie osobna strona.
export class Messages {
  readonly status: Locator;
  readonly alert: Locator;

  constructor(page: Page) {
    this.status = page.getByRole('status');
    this.alert = page.getByRole('alert');
  }
}
