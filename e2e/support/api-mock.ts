import { type Page, type Route } from '@playwright/test';

/**
 * Przechwytuje TYLKO żądania, które aplikacja wysyła w tle (fetch/XHR) pod daną ścieżkę API.
 * Zwykłe wejście na stronę w przeglądarce idzie do serwera bez zmian.
 * `handler: (route: Route) => Promise<void>` = parametr jest funkcją, która dostaje `route`
 * i robi z nim coś asynchronicznie (fulfill, abort, continue…).
 */
export async function routeApi(page: Page, pathname: string, handler: (route: Route) => Promise<void>) {
  await page.route(
    (url) => url.pathname === pathname,
    async (route) => {
      if (['fetch', 'xhr'].includes(route.request().resourceType())) {
        await handler(route);
      } else {
        await route.continue();
      }
    },
  );
}
