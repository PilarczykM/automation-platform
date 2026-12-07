import { test, expect, unique } from '../fixtures/api';

test('import realizacji pokazuje status każdego wiersza', async ({ page, api }) => {
  const employee = await api.createEmployee();
  const fileName = `${unique('grafik')}.csv`;
  const csv = [
    'NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ',
    `${employee.registryNumber};2026-11-02;08:00;16:00;`,
    `${employee.registryNumber.toLowerCase()};2026-11-02;09:00;17:00;`,
    'NIE-MA-TAKIEGO;2026-11-02;08:00;16:00;',
    `${employee.registryNumber};2026-11-03;8:00;16:00;`,
  ].join('\n');
  await page.goto('/imports');

  await page.getByLabel('Plik CSV z realizacjami').setInputFiles({
    name: fileName, mimeType: 'text/csv', buffer: Buffer.from(csv),
  });
  await page.getByRole('button', { name: 'Importuj realizacje' }).click();

  await expect(page.getByTestId('import-row-status-2')).toHaveText('OK');
  await expect(page.getByTestId('import-row-status-3')).toHaveText('DUPLIKAT_W_PLIKU');
  await expect(page.getByTestId('import-row-status-4')).toHaveText('PRACOWNIK_NIE_ISTNIEJE');
  await expect(page.getByTestId('import-row-status-5')).toHaveText('BLEDNE_DANE');
  await expect(page.getByRole('status')).toContainText(fileName);
  await expect(page.locator('#imports-history')).toContainText(fileName);
});

test('I2: plik z błędnym nagłówkiem jest odrzucony z komunikatem', async ({ page }) => {
  await page.goto('/imports');
  await page.getByLabel('Plik CSV z czasem pracy').setInputFiles({
    name: 'zly.csv', mimeType: 'text/csv', buffer: Buffer.from('A;B\n1;2\n'),
  });
  await page.getByRole('button', { name: 'Importuj czas pracy' }).click();

  await expect(page.getByRole('alert')).toContainText('Błędny nagłówek pliku');
  await expect(page.getByLabel('Plik CSV z czasem pracy')).toHaveAttribute('aria-invalid', 'true');
});
