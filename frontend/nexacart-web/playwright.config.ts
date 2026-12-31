import { defineConfig, devices } from '@playwright/test';
import { API_URL, EMPLOYEE, WEB_URL } from './e2e/settings';

const onServer = !!process.env['CI'];

/** Walks through the real store: this application, the API and a SQL Server database of its own. */
export default defineConfig({
  testDir: 'e2e',
  fullyParallel: true,
  forbidOnly: onServer,
  // A test that only passes the second time is still reported as flaky.
  retries: onServer ? 1 : 0,
  workers: onServer ? 2 : 3,
  timeout: 60_000,
  expect: { timeout: 10_000 },
  reporter: onServer ? [['github'], ['html', { open: 'never' }]] : [['list']],
  use: {
    baseURL: WEB_URL,
    locale: 'en-US',
    timezoneId: 'Africa/Cairo',
    actionTimeout: 10_000,
    trace: 'retain-on-failure',
  },
  projects: [
    {
      name: 'chrome',
      // The browser that is already installed, so nothing has to be downloaded.
      use: { ...devices['Desktop Chrome'], channel: 'chrome' },
    },
  ],
  webServer: [
    {
      name: 'API',
      command: 'node e2e/start-api.mjs',
      url: `${API_URL}/health`,
      timeout: 240_000,
      stdout: 'pipe',
      env: {
        ASPNETCORE_ENVIRONMENT: 'Development',
        ASPNETCORE_URLS: API_URL,
        Email__WebBaseUrl: WEB_URL,
        SuperAdmin__Email: EMPLOYEE.email,
        SuperAdmin__Password: EMPLOYEE.password,
      },
    },
    {
      name: 'Web',
      // As it is published, with its budgets and without development tools.
      command: `npx ng serve --configuration production --port ${new URL(WEB_URL).port} --proxy-config e2e/proxy.conf.json --live-reload=false`,
      url: WEB_URL,
      timeout: 240_000,
    },
  ],
});
