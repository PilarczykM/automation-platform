import { type Locator, type Page } from '@playwright/test';
import { Messages } from './messages.component';

type EmployeeForm = { registryNumber: string; firstName: string; lastName: string; rcpCardNumber?: string };

export class EmployeesPage {
  readonly messages: Messages;
  readonly listHeading: Locator;
  readonly formHeading: Locator;
  readonly addButton: Locator;
  readonly statusFilter: Locator;
  readonly table: Locator;
  readonly rows: Locator;

  constructor(private readonly page: Page) {
    this.messages = new Messages(page);
    this.listHeading = page.getByRole('heading', { name: 'Lista pracowników' });
    this.formHeading = page.getByRole('heading', { name: 'Dodaj pracownika' });
    this.addButton = page.getByRole('button', { name: 'Dodaj pracownika' });
    this.statusFilter = page.getByLabel('Status');
    this.table = page.locator('#employees-table');
    this.rows = page.getByRole('row');
  }

  async goto() {
    await this.page.goto('/employees');
    await this.table.waitFor();
  }

  async addEmployee(employee: EmployeeForm) {
    await this.page.getByLabel('Numer ewidencyjny').fill(employee.registryNumber);
    if (employee.rcpCardNumber) await this.page.getByLabel('Numer karty RCP').fill(employee.rcpCardNumber);
    await this.page.getByLabel('Imię').fill(employee.firstName);
    await this.page.getByLabel('Nazwisko').fill(employee.lastName);
    await this.addButton.click();
  }

  async filterByStatus(status: 'Wszyscy' | 'Aktywni' | 'Nieaktywni') {
    await this.statusFilter.selectOption(status);
  }

  row(registryNumber: string): Locator {
    return this.page.getByTestId(`employee-row-${registryNumber}`);
  }

  status(registryNumber: string): Locator {
    return this.row(registryNumber).getByTestId('employee-status');
  }

  deactivateButton(registryNumber: string): Locator {
    return this.row(registryNumber).getByRole('button', { name: `Dezaktywuj ${registryNumber}` });
  }
}
