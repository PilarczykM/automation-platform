import { test, expect } from '../../fixtures';
import { routeApi } from '../../support/api-mock';

test('błąd serwera przy dezaktywacji: komunikat, a pracownik zostaje aktywny', async ({ page, employee, employeesPage, api }) => {
  await employeesPage.goto();
  // Mock tylko dla POST na adres dezaktywacji TEGO pracownika
  await routeApi(page, `/api/employees/${employee.id}/deactivate`, async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ status: 500, body: 'Internal Server Error' });
    } else {
      await route.continue();
    }
  });

  await employeesPage.deactivateButton(employee.registryNumber).click();

  await expect(employeesPage.messages.alert).toHaveText('Wystąpił błąd serwera (500). Spróbuj ponownie.');
  await expect(employeesPage.status(employee.registryNumber)).toHaveText('Aktywny');
  // Serwer nigdy nie dostał żądania – w API pracownik jest aktywny
  expect((await api.getEmployee(employee.id)).active).toBe(true);
});

test('brak połączenia przy filtrowaniu pokazuje komunikat', async ({ page, employeesPage }) => {
  await employeesPage.goto();
  await routeApi(page, '/api/employees', (route) => route.abort());

  await employeesPage.filterByStatus('Aktywni');

  await expect(employeesPage.messages.alert).toHaveText('Brak połączenia z serwerem.');
});
