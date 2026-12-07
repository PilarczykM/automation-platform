import { request, type FullConfig } from '@playwright/test';

export const USERS = {
  admin: { login: 'admin', password: 'admin123' },
  viewer: { login: 'viewer', password: 'viewer123' },
} as const;

export const storageStatePath = (role: keyof typeof USERS) => `.auth/smoke/${role}.json`;

async function waitForApp(baseURL: string) {
  const ctx = await request.newContext({ baseURL });
  for (let i = 0; i < 60; i++) {
    try {
      if ((await ctx.get('/healthz')).ok()) return ctx.dispose();
    } catch {
      // aplikacja jeszcze startuje
    }
    await new Promise((r) => setTimeout(r, 1000));
  }
  throw new Error(`Aplikacja pod ${baseURL} nie odpowiada na /healthz`);
}

// Logowanie przez POST /api/auth/login i zapis sesji (cookie) jako storageState.
export default async function globalSetup(config: FullConfig) {
  const baseURL = config.projects[0].use.baseURL!;
  await waitForApp(baseURL);
  for (const role of Object.keys(USERS) as (keyof typeof USERS)[]) {
    const ctx = await request.newContext({ baseURL });
    const res = await ctx.post('/api/auth/login', { data: USERS[role] });
    if (!res.ok()) throw new Error(`Logowanie ${role} nie powiodło się: ${res.status()}`);
    await ctx.storageState({ path: storageStatePath(role) });
    await ctx.dispose();
  }
}
