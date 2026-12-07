import { test, expect } from '../fixtures';
import { EmployeesPage } from '../pages/employees.page';
import { Api } from '../support/api';
import { uniqueNumber } from '../support/data';
import { users } from '../support/users';

// Plik *.viewer.spec.ts → projekt "viewer": test startuje zalogowany jako viewer.
test('U1: viewer widzi listę, ale nie widzi operacji zapisu', async ({ page, browser, employeesPage }) => {
  // Przygotowanie: aktywny pracownik, dodany przez admina (osobny kontekst z sesją admina).
  // Bez niego „brak przycisku Dezaktywuj” przeszedłby też na pustej liście (asercja negatywna, moduł 01).
  const adminContext = await browser.newContext({ storageState: users.admin.storageState });
  const adminApi = new Api(adminContext.request);
  const employee = await adminApi.createEmployee();

  // try/finally: blok finally wykona się zawsze, także gdy asercja w try padnie – to nasze sprzątanie
  try {
    await employeesPage.goto();

    await expect(page.getByTestId('current-user')).toHaveText('viewer (VIEWER)');
    await expect(employeesPage.listHeading).toBeVisible();
    // Najpierw pewność, że lista pokazuje dane: wiersz pracownika jest widoczny…
    const row = employeesPage.row(employee.registryNumber);
    await expect(row).toBeVisible();
    // …i dopiero wtedy, że brakuje operacji zapisu
    await expect(row.getByRole('button', { name: /^Dezaktywuj / })).toHaveCount(0);
    await expect(employeesPage.addButton).toHaveCount(0);
  } finally {
    await adminApi.deactivate(employee.id);
    await adminContext.close();
  }
});

test('U2: brak przycisku to nie blokada – serwer i tak odrzuca zapis viewera', async ({ page, employeesPage }) => {
  await employeesPage.goto();
  await expect(employeesPage.listHeading).toBeVisible();
  await expect(employeesPage.addButton).toHaveCount(0);

  // page.request współdzieli ciasteczka z przeglądarką – żądanie idzie jako viewer.
  // Surowe żądanie, nie klient Api: odpowiedź 403 jest tematem testu.
  const response = await page.request.post('/api/employees', {
    data: { registryNumber: uniqueNumber(), firstName: 'Anna', lastName: 'Nowak' },
  });

  expect(response.status()).toBe(403);
  expect((await response.json()).error.code).toBe('U2_BRAK_UPRAWNIEN');
});

test('viewer widzi pracownika dodanego przez admina', async ({ page, browser, employeesPage }) => {
  const registryNumber = uniqueNumber();

  // Viewer ma już otwartą listę pracowników
  await employeesPage.goto();
  await expect(employeesPage.listHeading).toBeVisible();

  // Drugi użytkownik: osobny kontekst z sesją admina. Page object działa na każdej stronie.
  const adminContext = await browser.newContext({ storageState: users.admin.storageState });
  const adminEmployees = new EmployeesPage(await adminContext.newPage());
  await adminEmployees.goto();
  await adminEmployees.addEmployee({ registryNumber, firstName: 'Anna', lastName: 'Nowak' });
  await expect(adminEmployees.messages.status).toHaveText(`Dodano pracownika ${registryNumber}.`);
  await adminContext.close();

  // Viewer: po odświeżeniu strony widzi nowego pracownika
  await page.reload();
  await expect(employeesPage.status(registryNumber)).toHaveText('Aktywny');
});
