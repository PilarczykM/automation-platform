import { type Locator, type Page } from '@playwright/test';
import { Messages } from './messages.component';

type RealizationForm = { employeeId: number; date: string; planFrom: string; planTo: string };

export class RealizationsPage {
  readonly messages: Messages;
  readonly formHeading: Locator;

  constructor(private readonly page: Page) {
    this.messages = new Messages(page);
    this.formHeading = page.getByRole('heading', { name: 'Dodaj realizację' });
  }

  async goto() {
    await this.page.goto('/realizations');
    await this.page.getByRole('table').waitFor();
  }

  async addRealization(realization: RealizationForm) {
    // exact: etykiety „Filtr: pracownik” i „Data od” też zawierają te słowa
    await this.page.getByLabel('Pracownik', { exact: true }).selectOption(String(realization.employeeId));
    await this.page.getByLabel('Data', { exact: true }).fill(realization.date);
    await this.page.getByLabel('Plan od').fill(realization.planFrom);
    await this.page.getByLabel('Plan do').fill(realization.planTo);
    await this.page.getByRole('button', { name: 'Dodaj realizację' }).click();
  }

  /** Wiersz realizacji pracownika – szukamy po numerze, bo w tabeli są dane wszystkich testów. */
  row(registryNumber: string): Locator {
    return this.page.getByRole('row').filter({ hasText: registryNumber });
  }

  async enterActualHours(registryNumber: string, from: string, to: string) {
    const row = this.row(registryNumber);
    await row.getByRole('button', { name: /^Edytuj realizację/ }).click();
    await row.getByLabel('Realizacja od').fill(from);
    await row.getByLabel('Realizacja do').fill(to);
    await row.getByRole('button', { name: 'Zapisz' }).click();
  }
}
