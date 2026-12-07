import { test, expect } from '../fixtures';

// Każdy test sam przygotowuje swojego pracownika (fixture `employee`) – brak zależności między testami.
test('filtr „Nieaktywni” pokazuje dezaktywowanego pracownika i ukrywa aktywnego', async ({ employee, api, employeesPage }) => {
  // `employee` jest aktywny (sprząta go fixture); drugiego od razu dezaktywujemy – to też jego sprzątanie
  const inactive = await api.createEmployee();
  await api.deactivate(inactive.id);
  await employeesPage.goto();
  // Punkt wyjścia: bez filtra widać obu – dzięki temu zniknięcie wiersza po filtrze coś znaczy
  await expect(employeesPage.row(employee.registryNumber)).toBeVisible();

  await employeesPage.filterByStatus('Nieaktywni');

  await expect(employeesPage.status(inactive.registryNumber)).toHaveText('Nieaktywny');
  // Uwaga z review AI: bez tej asercji test przeszedłby także wtedy, gdy filtr nic nie filtruje
  await expect(employeesPage.row(employee.registryNumber)).toHaveCount(0);
  await expect(employeesPage.statusFilter).toHaveValue('false');
});

test('filtr „Aktywni” ukrywa dezaktywowanego pracownika i pokazuje aktywnego', async ({ employee, api, employeesPage }) => {
  const inactive = await api.createEmployee();
  await api.deactivate(inactive.id);
  await employeesPage.goto();
  // Punkt wyjścia: bez filtra widać obu – dzięki temu zniknięcie wiersza po filtrze coś znaczy
  await expect(employeesPage.row(inactive.registryNumber)).toBeVisible();

  await employeesPage.filterByStatus('Aktywni');

  await expect(employeesPage.row(inactive.registryNumber)).toHaveCount(0);
  await expect(employeesPage.status(employee.registryNumber)).toHaveText('Aktywny');
});
