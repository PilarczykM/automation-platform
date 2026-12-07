import { test, expect, request } from '@playwright/test';
import { storageStatePath } from '../global-setup';

test('U3: API bez zalogowania zwraca 401', async ({ baseURL }) => {
  // Jawnie pusty storageState: newContext() w runnerze dziedziczy sesję z projektu.
  const anonymous = await request.newContext({ baseURL, storageState: { cookies: [], origins: [] } });
  const res = await anonymous.get('/api/employees');
  expect(res.status()).toBe(401);
  expect((await res.json()).error.code).toBe('U3_NIEZALOGOWANY');
  await anonymous.dispose();
});

test('U2: viewer dostaje 403 przy zapisie, niezależnie od UI', async ({ baseURL }) => {
  const viewer = await request.newContext({ baseURL, storageState: storageStatePath('viewer') });
  const res = await viewer.post('/api/employees', {
    data: { registryNumber: 'X', firstName: 'A', lastName: 'B' },
  });
  expect(res.status()).toBe(403);
  expect((await res.json()).error.code).toBe('U2_BRAK_UPRAWNIEN');
  await viewer.dispose();
});
