const baseUrl = process.env.BASE_URL ?? 'http://localhost:8080';

async function call(method, path, { body, cookie } = {}) {
  const res = await fetch(new URL(path, baseUrl), {
    method,
    headers: { 'Content-Type': 'application/json', ...(cookie ? { Cookie: cookie } : {}) },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!res.ok) {
    throw new Error(`${method} ${path}: ${res.status} ${await res.text()}`);
  }
  return res;
}

const login = await call('POST', '/api/auth/login', { body: { login: 'admin', password: 'admin123' } });
const cookie = login.headers.get('set-cookie').split(';')[0];

await call('POST', '/api/test/reset', { cookie });

const people = [
  ['EW-101', 'RCP-101', 'Anna', 'Nowak'],
  ['EW-102', 'RCP-102', 'Piotr', 'Wiśniewski'],
  ['EW-103', '', 'Katarzyna', 'Wójcik'],
  ['EW-104', 'RCP-104', 'Tomasz', 'Kamiński'],
  ['EW-105', '', 'Magdalena', 'Lewandowska'],
];

for (const [registryNumber, rcpCardNumber, firstName, lastName] of people) {
  const res = await call('POST', '/api/employees', { cookie, body: { registryNumber, rcpCardNumber, firstName, lastName } });
  const { id } = await res.json();
  await call('POST', '/api/realizations', {
    cookie,
    body: { employeeId: id, dateFrom: '2026-10-01', dateTo: '2026-10-07', planFrom: '08:00', planTo: '16:00' },
  });
}

const csv = 'NUMER_KARTY_RCP;DATA;WEJSCIE;WYJSCIE\nRCP-101;2026-10-01;07:58;16:03\nRCP-102;2026-10-01;08:10;16:00\n';
const form = new FormData();
form.append('file', new Blob([csv], { type: 'text/csv' }), 'rcp-pazdziernik.csv');
const upload = await fetch(new URL('/api/imports/work-time', baseUrl), { method: 'POST', headers: { Cookie: cookie }, body: form });
if (!upload.ok) {
  throw new Error(`POST /api/imports/work-time: ${upload.status} ${await upload.text()}`);
}

console.log(`Dane do pomiaru Lighthouse zapisane w ${baseUrl}: ${people.length} pracowników, ${people.length * 7} realizacji, 1 import.`);
