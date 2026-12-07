import { test, expect } from '../../fixtures';
import { routeApi } from '../../support/api-mock';

test('błąd serwera przy filtrowaniu pokazuje komunikat, a lista zostaje bez zmian', async ({ page, employee, employeesPage }) => {
  // `employee` to aktywny pracownik z API (fixture sprawdza 201 i sprząta po teście)
  await employeesPage.goto();
  const row = employeesPage.row(employee.registryNumber);
  await expect(row).toBeVisible();
  await routeApi(page, '/api/employees', (route) => route.fulfill({ status: 500, body: 'Internal Server Error' }));

  await employeesPage.filterByStatus('Nieaktywni');

  await expect(employeesPage.messages.alert).toHaveText('Wystąpił błąd serwera (500). Spróbuj ponownie.');
  // Stara lista zostaje. Gdyby tabela się podmieniła (filtr „Nieaktywni”), naszego AKTYWNEGO pracownika by na niej nie było
  await expect(row).toBeVisible();
  await expect(employeesPage.status(employee.registryNumber)).toHaveText('Aktywny');
});
