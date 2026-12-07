import { test, expect } from '@playwright/test';
import { users } from '../../support/users';
import { uniqueNumber } from '../../support/data';

// Testy reguł API celowo NIE używają klienta Api: status i kod błędu są tu tematem testu.
// Projekt "anonim" – każdy test zaczyna niezalogowany, więc logujemy się na początku.
test.beforeEach(async ({ request }) => {
  const response = await request.post('/api/auth/login', {
    data: { login: users.admin.login, password: users.admin.password },
  });
  expect(response.status()).toBe(200);
});

test('admin dodaje pracownika i może go pobrać po id', async ({ request }) => {
  const registryNumber = uniqueNumber();

  const create = await request.post('/api/employees', {
    data: { registryNumber, firstName: 'Anna', lastName: 'Nowak' },
  });

  expect(create.status()).toBe(201);
  const created = await create.json();
  expect(created).toMatchObject({ registryNumber, firstName: 'Anna', lastName: 'Nowak', active: true });

  const get = await request.get(`/api/employees/${created.id}`);

  expect(get.status()).toBe(200);
  expect(await get.json()).toEqual(created);
});

test('P3: puste imię daje 400 z polem firstName', async ({ request }) => {
  const response = await request.post('/api/employees', {
    data: { registryNumber: uniqueNumber(), firstName: '', lastName: 'Nowak' },
  });

  expect(response.status()).toBe(400);
  const { error } = await response.json();
  expect(error.code).toBe('P3_IMIE_PUSTE');
  expect(error.field).toBe('firstName');
});

// P3 mówi „puste po przycięciu spacji”, więc same spacje to też puste imię.
test('P3: imię z samych spacji też jest puste', async ({ request }) => {
  const response = await request.post('/api/employees', {
    data: { registryNumber: uniqueNumber(), firstName: '   ', lastName: 'Nowak' },
  });

  expect(response.status()).toBe(400);
  const { error } = await response.json();
  expect(error.code).toBe('P3_IMIE_PUSTE');
  expect(error.field).toBe('firstName');
});

test('P1: duplikat numeru ewidencyjnego daje 409', async ({ request }) => {
  const registryNumber = uniqueNumber();
  const first = await request.post('/api/employees', {
    data: { registryNumber, firstName: 'Anna', lastName: 'Nowak' },
  });
  expect(first.status()).toBe(201);

  const duplicate = await request.post('/api/employees', {
    data: { registryNumber, firstName: 'Jan', lastName: 'Kowalski' },
  });

  expect(duplicate.status()).toBe(409);
  expect((await duplicate.json()).error.code).toBe('P1_NUMER_EWIDENCYJNY_ZAJETY');
});

test('P6: numer różniący się wielkością liter i spacjami to też duplikat', async ({ request }) => {
  const registryNumber = uniqueNumber();
  const first = await request.post('/api/employees', { data: { registryNumber, firstName: 'Anna', lastName: 'Nowak' } });
  // Strażnik: bez pierwszego pracownika 409 niczego by nie dowodziło
  expect(first.status()).toBe(201);

  const duplicate = await request.post('/api/employees', {
    data: { registryNumber: ` ${registryNumber.toLowerCase()} `, firstName: 'Jan', lastName: 'Kowalski' },
  });

  expect(duplicate.status()).toBe(409);
  expect((await duplicate.json()).error.code).toBe('P1_NUMER_EWIDENCYJNY_ZAJETY');
});
