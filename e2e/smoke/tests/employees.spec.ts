import { test, expect, unique } from '../fixtures/api';

test('admin dodaje pracownika przez formularz', async ({ page }) => {
  const number = unique('EW');
  await page.goto('/employees');

  await page.getByLabel('Numer ewidencyjny').fill(number);
  await page.getByLabel('Imię').fill('Anna');
  await page.getByLabel('Nazwisko').fill('Nowak');
  await page.getByRole('button', { name: 'Dodaj pracownika' }).click();

  await expect(page.getByRole('status')).toHaveText(`Dodano pracownika ${number}.`);
  await expect(page.getByTestId(`employee-row-${number}`)).toContainText('Aktywny');
});

test('P1: duplikat numeru ewidencyjnego pokazuje błąd z backendu (409)', async ({ page, api }) => {
  const existing = await api.createEmployee();
  await page.goto('/employees');

  await page.getByLabel('Numer ewidencyjny').fill(existing.registryNumber.toLowerCase() + ' ');
  await page.getByLabel('Imię').fill('Anna');
  await page.getByLabel('Nazwisko').fill('Nowak');
  const response = page.waitForResponse((r) => r.url().endsWith('/employees') && r.request().method() === 'POST');
  await page.getByRole('button', { name: 'Dodaj pracownika' }).click();

  expect((await response).status()).toBe(409);
  await expect(page.getByRole('alert')).toHaveText('Pracownik o tym numerze ewidencyjnym już istnieje.');
  await expect(page.getByLabel('Numer ewidencyjny')).toHaveAttribute('aria-invalid', 'true');
});

test('P4: dezaktywacja zmienia status, dane zostają', async ({ page, api }) => {
  const employee = await api.createEmployee({ rcpCardNumber: unique('RCP') });
  await page.goto('/employees');
  const row = page.getByTestId(`employee-row-${employee.registryNumber}`);

  await row.getByRole('button', { name: `Dezaktywuj ${employee.registryNumber}` }).click();

  await expect(row.getByTestId('employee-status')).toHaveText('Nieaktywny');
  await expect(row).toContainText(employee.rcpCardNumber!);
  await expect(row.getByRole('button', { name: `Aktywuj ${employee.registryNumber}` })).toBeVisible();
});
