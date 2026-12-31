import { defineConfig, devices } from '@playwright/test';
import { e2eEnv } from './support/env';

const browserChannel = process.env['E2E_BROWSER_CHANNEL'] ?? 'chrome';
const channelUse = browserChannel === 'chromium' ? {} : { channel: browserChannel as 'chrome' };
const backendCommand =
  process.platform === 'win32'
    ? 'powershell -NoProfile -ExecutionPolicy Bypass -File e2e/scripts/start-backend.ps1'
    : 'pwsh -NoProfile -File e2e/scripts/start-backend.ps1';

export default defineConfig({
  globalSetup: './support/global-setup.ts',
  fullyParallel: true,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 2 : 0,
  workers: process.env['CI'] ? 2 : 1,
  timeout: 60_000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { outputFolder: 'playwright-report', open: 'never' }]],
  outputDir: 'test-results',
  use: {
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    actionTimeout: 15_000,
    navigationTimeout: 30_000,
  },
  projects: [
    {
      name: 'customer-web',
      testDir: './customer-web',
      use: { ...devices['Desktop Chrome'], ...channelUse, baseURL: e2eEnv.customerUrl },
    },
    {
      name: 'admin-web',
      testDir: './admin-web',
      use: { ...devices['Desktop Chrome'], ...channelUse, baseURL: e2eEnv.adminUrl },
    },
  ],
  webServer: [
    {
      command: backendCommand,
      url: `${e2eEnv.backendUrl}/health`,
      cwd: e2eEnv.repoRoot,
      reuseExistingServer: e2eEnv.reuseServers,
      timeout: 180_000,
      stdout: 'pipe',
      stderr: 'pipe',
    },
    {
      command: 'npm --prefix apps/customer-web start',
      url: e2eEnv.customerUrl,
      cwd: e2eEnv.repoRoot,
      reuseExistingServer: e2eEnv.reuseServers,
      timeout: 180_000,
      stdout: 'pipe',
      stderr: 'pipe',
    },
    {
      command: 'npm --prefix apps/admin-web start',
      url: e2eEnv.adminUrl,
      cwd: e2eEnv.repoRoot,
      reuseExistingServer: e2eEnv.reuseServers,
      timeout: 180_000,
      stdout: 'pipe',
      stderr: 'pipe',
    },
  ],
});
