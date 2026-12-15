import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

import {
  computeExpiresAt,
  extractDomain,
  formatBytes,
  formatTimeLeft,
  isCapturableUrl,
  isExpired,
  selectEvictionIds
} from '../src/utils.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const rootDir = path.resolve(__dirname, '..');

test('manifest.json is valid and all referenced files exist', () => {
  const manifestPath = path.join(rootDir, 'manifest.json');
  const manifest = JSON.parse(fs.readFileSync(manifestPath, 'utf8'));

  assert.equal(manifest.manifest_version, 3);
  assert.ok(fs.existsSync(path.join(rootDir, manifest.background.service_worker)));
  assert.ok(fs.existsSync(path.join(rootDir, manifest.action.default_popup)));
  assert.ok(fs.existsSync(path.join(rootDir, manifest.side_panel.default_path)));

  for (const iconPath of Object.values(manifest.icons)) {
    assert.ok(fs.existsSync(path.join(rootDir, iconPath)), `Missing icon: ${iconPath}`);
  }
});

test('computeExpiresAt handles timed and session-only TTLs', () => {
  const now = 1_700_000_000_000;
  assert.equal(computeExpiresAt(now, 30), now + 30 * 60_000);
  assert.equal(computeExpiresAt(now, 0), null);
  assert.equal(computeExpiresAt(now, -5), null);
});

test('isExpired respects pinned and session-only entries', () => {
  const now = 1_700_000_100_000;
  assert.equal(isExpired({ pinned: false, expiresAt: now - 1 }, now), true);
  assert.equal(isExpired({ pinned: false, expiresAt: now }, now), true);
  assert.equal(isExpired({ pinned: false, expiresAt: now + 1000 }, now), false);
  assert.equal(isExpired({ pinned: true, expiresAt: now - 5000 }, now), false);
  assert.equal(isExpired({ pinned: false, expiresAt: null }, now), false);
});

test('selectEvictionIds evicts oldest unpinned items first', () => {
  const items = [
    { id: 'a', createdAt: 100, pinned: true },
    { id: 'b', createdAt: 200, pinned: false },
    { id: 'c', createdAt: 300, pinned: false },
    { id: 'd', createdAt: 400, pinned: false }
  ];
  assert.deepEqual(selectEvictionIds(items, 2), ['b', 'c']);
  assert.deepEqual(selectEvictionIds(items, 4), []);
});

test('formatBytes formats B, KB, and MB cleanly', () => {
  assert.equal(formatBytes(0), '0 B');
  assert.equal(formatBytes(512), '512 B');
  assert.equal(formatBytes(1024 * 94), '94 KB');
  assert.equal(formatBytes(1024 * 1024 * 1.5), '1.5 MB');
});

test('formatTimeLeft indicates urgent, pinned, session, and expired states', () => {
  const now = 1_700_000_000_000;
  assert.equal(formatTimeLeft({ pinned: true, expiresAt: now - 10 }, now).text, 'Pinned');
  assert.equal(formatTimeLeft({ pinned: false, expiresAt: null }, now).text, 'Session');
  assert.equal(formatTimeLeft({ pinned: false, expiresAt: now - 1 }, now).expired, true);

  const urgent = formatTimeLeft({ pinned: false, expiresAt: now + 3 * 60_000 }, now);
  assert.equal(urgent.text, '3m left');
  assert.equal(urgent.urgent, true);

  const normal = formatTimeLeft({ pinned: false, expiresAt: now + 90 * 60_000 }, now);
  assert.equal(normal.text, '1h 30m');
  assert.equal(normal.urgent, false);
});

test('isCapturableUrl blocks internal browser and webstore URLs', () => {
  assert.equal(isCapturableUrl('https://gemini.google.com/app'), true);
  assert.equal(isCapturableUrl('http://localhost:3000'), true);
  assert.equal(isCapturableUrl('chrome://extensions'), false);
  assert.equal(isCapturableUrl('chrome-extension://abc/popup.html'), false);
  assert.equal(isCapturableUrl('https://chromewebstore.google.com/detail/xyz'), false);
  assert.equal(isCapturableUrl(''), false);
});

test('extractDomain parses clean hostname', () => {
  assert.equal(extractDomain('https://www.github.com/issues'), 'github.com');
  assert.equal(extractDomain('https://gemini.google.com/app'), 'gemini.google.com');
  assert.equal(extractDomain(''), 'clipboard');
});
