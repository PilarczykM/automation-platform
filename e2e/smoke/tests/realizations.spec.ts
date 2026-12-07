import { test, expect } from '../fixtures/api';

test('dodanie realizacji i edycja inline (R5)', async ({ page, api }) => {
  const employee = await api.createEmployee();
  await page.goto('/realizations');

  await page.getByLabel('Pracownik', { exact: true }).selectOption(String(employee.id));
  await page.getByLabel('Data', { exact: true }).fill('2026-10-01');
  await page.getByLabel('Plan od').fill('08:00');
  await page.getByLabel('Plan do').fill('16:00');
  await page.getByRole('button', { name: 'Dodaj realizację' }).click();

  await expect(page.getByRole('status')).toHaveText('Dodano 1 realizacji.');
  const row = page.getByRole('row').filter({ hasText: employee.registryNumber });
  await expect(row).toContainText('2026-10-01');

  await row.getByRole('button', { name: /^Edytuj realizację/ }).click();
  await row.getByLabel('Realizacja od').fill('08:05');
  await row.getByRole('button', { name: 'Zapisz' }).click();
  await expect(row.getByRole('alert')).toContainText('razem albo wcale');

  await row.getByLabel('Realizacja do').fill('15:55');
  await row.getByRole('button', { name: 'Zapisz' }).click();
  await expect(row.getByTestId('actual-to')).toHaveText('15:55');
  await expect(page.getByRole('status')).toContainText('Zapisano realizację');
});
