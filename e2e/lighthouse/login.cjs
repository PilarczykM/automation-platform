module.exports = async (browser, { url }) => {
  const page = await browser.newPage();
  const origin = new URL(url).origin;
  if (new URL(url).pathname === '/login') {
    await page.deleteCookie(...(await page.cookies(origin)));
    await page.close();
    return;
  }
  if ((await page.cookies(origin)).some((c) => c.name === 'session')) {
    await page.close();
    return;
  }
  await page.goto(`${origin}/login`);
  await page.waitForSelector('#login');
  await page.type('#login', 'admin');
  await page.type('#password', 'admin123');
  await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle0' }).catch(() => {}), page.click('button[type=submit]')]);
  await page.waitForSelector('#employees-table');
  await page.close();
};
