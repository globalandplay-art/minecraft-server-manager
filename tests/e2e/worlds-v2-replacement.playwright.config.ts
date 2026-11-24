import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: '.',
  testMatch: 'worlds-v2-replacement.spec.ts',
  globalSetup: './fixtures/worlds-v2-replacement-browser-setup.ts',
  workers: 1,
  retries: 0,
  outputDir: '../../test-results/worlds-v2-replacement-browser',
  reporter: 'list',
  use: {
    baseURL: 'http://127.0.0.1:3000',
    screenshot: 'only-on-failure',
    trace: 'retain-on-failure',
  },
  projects: [{ name: 'chrome', use: { ...devices['Desktop Chrome'], channel: 'chrome' } }],
});
