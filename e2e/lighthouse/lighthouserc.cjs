const { chromium } = require('playwright-core');

const baseUrl = process.env.BASE_URL ?? 'http://localhost:8080';

module.exports = {
  ci: {
    collect: {
      url: ['/login', '/employees', '/realizations', '/imports'].map((path) => `${baseUrl}${path}`),
      numberOfRuns: 3,
      chromePath: process.env.CHROME_PATH ?? chromium.executablePath(),
      puppeteerScript: './login.cjs',
      puppeteerLaunchOptions: { args: ['--no-sandbox', '--headless=new'] },
      settings: {
        preset: 'desktop',
        disableStorageReset: true,
      },
    },
    assert: {
      assertions: {
        'categories:accessibility': ['error', { minScore: 0.95, aggregationMethod: 'median' }],
        'categories:best-practices': ['error', { minScore: 0.9, aggregationMethod: 'median' }],
        'categories:performance': ['error', { minScore: 0.8, aggregationMethod: 'median' }],
      },
    },
    upload: {
      target: 'filesystem',
      outputDir: './reports',
    },
  },
};
