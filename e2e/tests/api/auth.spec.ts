import { test, expect } from '@playwright/test';
import { users } from '../../support/users';
import { uniqueNumber } from '../../support/data';

// Testy reguł API celowo NIE używają klienta Api: status i kod błędu są tu tematem testu.
test('admin loguje się przez API i API rozpoznaje go w kolejnych żądaniach', async ({ request }) => {
  const login = await request.post('/api/auth/login', {
    data: { login: users.admin.login, password: users.admin.password },
  });

  expect(login.status()).toBe(200);
  expect(await login.json()).toEqual({ login: 'admin', role: 'ADMIN' });

  const me = await request.get('/api/auth/me');

  expect(me.status()).toBe(200);
  expect(await me.json()).toEqual({ login: 'admin', role: 'ADMIN' });
});

test('błędne hasło daje 401 NIEPOPRAWNE_DANE_LOGOWANIA', async ({ request }) => {
  const response = await request.post('/api/auth/login', {
    data: { login: users.admin.login, password: 'zle-haslo' },
  });

  expect(response.status()).toBe(401);
  expect((await response.json()).error.code).toBe('NIEPOPRAWNE_DANE_LOGOWANIA');
});

test('U3: lista pracowników bez logowania daje 401', async ({ request }) => {
  const response = await request.get('/api/employees');

  expect(response.status()).toBe(401);
  expect((await response.json()).error.code).toBe('U3_NIEZALOGOWANY');
});

test('U2: viewer przegląda listę, ale nie może dodać pracownika', async ({ request }) => {
  await request.post('/api/auth/login', { data: { login: users.viewer.login, password: users.viewer.password } });

  const list = await request.get('/api/employees');
  expect(list.status()).toBe(200);

  const create = await request.post('/api/employees', {
    data: { registryNumber: uniqueNumber(), firstName: 'Anna', lastName: 'Nowak' },
  });
  expect(create.status()).toBe(403);
  expect((await create.json()).error.code).toBe('U2_BRAK_UPRAWNIEN');
});
