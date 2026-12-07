import { test as base } from '@playwright/test';
import { Api, type Employee } from './support/api';
import { LoginPage } from './pages/login.page';
import { EmployeesPage } from './pages/employees.page';
import { RealizationsPage } from './pages/realizations.page';

type Fixtures = {
  api: Api;
  /** Aktywny pracownik utworzony przez API; po teście dezaktywowany (także gdy test padnie). */
  employee: Employee;
  loginPage: LoginPage;
  employeesPage: EmployeesPage;
  realizationsPage: RealizationsPage;
};

export const test = base.extend<Fixtures>({
  // `request` ma sesję z projektu (storageState), więc w projekcie admin to API admina
  api: async ({ request }, use) => {
    await use(new Api(request));
  },
  employee: async ({ api }, use) => {
    const employee = await api.createEmployee();
    await use(employee);
    await api.deactivate(employee.id);
  },
  loginPage: async ({ page }, use) => {
    await use(new LoginPage(page));
  },
  employeesPage: async ({ page }, use) => {
    await use(new EmployeesPage(page));
  },
  realizationsPage: async ({ page }, use) => {
    await use(new RealizationsPage(page));
  },
});

export { expect } from '@playwright/test';
