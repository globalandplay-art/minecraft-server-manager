import { defineConfig } from '@playwright/test';
import base from './worlds-v2-replacement.playwright.config.js';

export default defineConfig({ ...base, testMatch: 'restic-repeated-restore.case.ts',
  outputDir: '../../test-results/restic-repeated-restore' });
