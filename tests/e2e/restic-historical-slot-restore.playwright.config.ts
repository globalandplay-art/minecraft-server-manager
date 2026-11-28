import { defineConfig } from '@playwright/test';
import base from './worlds-v2-replacement.playwright.config.js';

export default defineConfig({ ...base, testMatch: 'restic-historical-slot-restore.case.ts',
  outputDir: '../../test-results/restic-historical-slot-restore' });
