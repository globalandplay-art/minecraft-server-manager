import { defineConfig } from '@playwright/test';
import base from '../playwright.config.js';
process.env.MCSM_UPLOAD_E2E = '1';
export default defineConfig({ ...base, testDir: './e2e', testMatch: 'phase3-upload.spec.ts',
  globalSetup: './e2e/fixtures/phase3-upload-browser-setup.ts', webServer: [] });
