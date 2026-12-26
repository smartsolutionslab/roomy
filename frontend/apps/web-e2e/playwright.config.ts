import { defineConfig, devices } from '@playwright/test';

const gateway = 'https://localhost:7443';
const results = 'tmp/e2e';
const appHost = 'backend/tests/smoke-e2e-apphost/bin/Release/net11.0/Roomy.Smoke.TestAppHost.dll';

export default defineConfig({
  testDir: 'src',
  outputDir: `../../../${results}/traces`,
  reporter: 'list',
  forbidOnly: true,
  timeout: 60_000,
  expect: { timeout: 15_000 },
  use: {
    ...devices['Desktop Chrome'],
    baseURL: gateway,
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
  },
  webServer: {
    command: `mkdir -p ${results} && exec dotnet ${appHost} > ${results}/services.log 2>&1`,
    cwd: '../../..',
    // Without a session this answers 401, which Playwright accepts as a sign of life.
    url: `${gateway}/bff/user`,
    ignoreHTTPSErrors: true,
    timeout: 600_000,
    gracefulShutdown: { signal: 'SIGTERM', timeout: 60_000 },
  },
});
