import { defineConfig } from '@playwright/test';
import base from '../playwright.config.js';

process.env.MCSM_EXPORT_E2E = '1';
export default defineConfig({ ...base, testDir: './e2e', testMatch: 'phase3-export.spec.ts',
  globalSetup: './e2e/fixtures/phase3-export-browser-setup.ts', webServer: [] });
