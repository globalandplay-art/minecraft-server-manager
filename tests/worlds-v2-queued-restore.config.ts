import { defineConfig } from '@playwright/test';
import base from './e2e/worlds-v2-replacement.playwright.config.js';

process.env.MCSM_RESTORE_QUEUE_E2E = '1';
export default defineConfig({ ...base, testDir: './e2e', testMatch: 'worlds-v2-queued-restore.spec.ts',
  globalSetup: './e2e/fixtures/phase3-export-browser-setup.ts', outputDir: '../test-results/worlds-v2-queued-restore-browser' });
