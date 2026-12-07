import { test, expect } from '../../fixtures';

// Strona importów występuje w jednym teście, więc celowo nie ma page objectu:
// abstrakcja dla jednego użycia to więcej kodu bez zysku. Powstanie, gdy pojawi się drugi test.
test('import realizacji z CSV zapisuje poprawne wiersze i raportuje błędne', async ({ page, employee, api }) => {
  // Plik generujemy w teście – widać dokładnie, co jest w środku, i nie trzeba trzymać go w repo
  const csv = [
    'NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ',
    `${employee.registryNumber};2026-11-02;08:00;16:00;`,
    `${employee.registryNumber};2026-11-03;09:00;17:00;druga zmiana`,
    'NIE-MA-TAKIEGO;2026-11-02;08:00;16:00;',
  ].join('\n');

  await page.goto('/imports');
  await page.getByLabel('Plik CSV z realizacjami').setInputFiles({
    name: `grafik-${employee.registryNumber}.csv`,
    mimeType: 'text/csv',
    buffer: Buffer.from(csv),
  });
  await page.getByRole('button', { name: 'Importuj realizacje' }).click();

  // Numer wiersza = numer linii w pliku (nagłówek to linia 1)
  await expect(page.getByTestId('import-row-status-2')).toHaveText('OK');
  await expect(page.getByTestId('import-row-status-3')).toHaveText('OK');
  await expect(page.getByTestId('import-row-status-4')).toHaveText('PRACOWNIK_NIE_ISTNIEJE');

  // Wynik w systemie: dokładnie dwie realizacje (api sprawdza 200). API zwraca je posortowane po dacie
  const realizations = await api.realizationsOf(employee.id);
  expect(realizations).toHaveLength(2); // wiersz z nieistniejącym pracownikiem nie zapisał się
  expect(realizations).toMatchObject([
    { date: '2026-11-02', planFrom: '08:00', planTo: '16:00' },
    { date: '2026-11-03', planFrom: '09:00', planTo: '17:00', comment: 'druga zmiana' },
  ]);
});
