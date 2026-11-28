import { startWorldsBrowserFixture } from './worlds-v2-browser-setup.js';

export default function setup() {
  return startWorldsBrowserFixture('tests/e2e/fixtures/phase3-upload-api.ts');
}
