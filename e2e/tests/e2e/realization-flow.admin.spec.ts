import { test, expect } from '../../fixtures';

// Fixture `employee` tworzy pracownika przez API i sprząta po teście – bez let i afterEach.
test('TC-05: admin planuje zmianę pracownika i rozlicza przepracowane godziny', async ({
  employee,
  realizationsPage,
  api,
}) => {
  // Krok 1
  await realizationsPage.goto();
  await expect(realizationsPage.formHeading).toBeVisible();

  // Krok 2
  await realizationsPage.addRealization({ employeeId: employee.id, date: '2026-10-01', planFrom: '08:00', planTo: '16:00' });

  await expect(realizationsPage.messages.status).toHaveText('Dodano 1 realizacji.');
  const row = realizationsPage.row(employee.registryNumber);
  await expect(row.getByRole('cell').first()).toHaveText('2026-10-01');
  await expect(row.getByTestId('plan-from')).toHaveText('08:00');
  await expect(row.getByTestId('plan-to')).toHaveText('16:00');
  await expect(row.getByTestId('actual-from')).toBeEmpty();
  await expect(row.getByTestId('actual-to')).toBeEmpty();

  // Krok 3
  await realizationsPage.enterActualHours(employee.registryNumber, '08:05', '15:55');

  await expect(realizationsPage.messages.status).toContainText('Zapisano realizację');
  await expect(row.getByTestId('actual-from')).toHaveText('08:05');
  await expect(row.getByTestId('actual-to')).toHaveText('15:55');

  // Krok 4
  expect(await api.realizationsOf(employee.id)).toMatchObject([
    { date: '2026-10-01', planFrom: '08:00', planTo: '16:00', actualFrom: '08:05', actualTo: '15:55' },
  ]);
});
