/*
 * SPDX-License-Identifier: GPL-3.0-or-later
 *
 * This file is part of colopresso
 *
 * Copyright (C) 2025-2026 COLOPL, Inc.
 *
 * Author: Go Kudo <g-kudo@colopl.co.jp>
 * Developed with AI (LLM) code assistance. See `NOTICE` for details.
 */

import assert from 'node:assert/strict';
import path from 'node:path';
import { after, beforeEach, test } from 'node:test';
import { createServer } from 'vite';

const values = new Map();
globalThis.localStorage = {
  getItem: (key) => values.get(key) ?? null,
  setItem: (key, value) => values.set(key, String(value)),
  removeItem: (key) => values.delete(key),
  clear: () => values.clear(),
};

const server = await createServer({
  root: path.resolve(import.meta.dirname, '../..'),
  configFile: false,
  appType: 'custom',
  logLevel: 'error',
  optimizeDeps: { noDiscovery: true },
  server: { middlewareMode: true, hmr: false, ws: false, watch: null },
});

after(() => server.close());

const { collectSettings, startSettingsExport } = await server.ssrLoadModule('/electron/app/settingsExport.ts');
const { default: Storage } = await server.ssrLoadModule('/shared/core/storage.ts');
const { saveFormatConfig, saveSelectedFormatId } = await server.ssrLoadModule('/shared/core/configStore.ts');
const { getFormat } = await server.ssrLoadModule('/shared/formats/index.ts');
const { SETTINGS_SCHEMA_VERSION } = await server.ssrLoadModule('/shared/types/index.ts');

const settle = () => new Promise((resolve) => setTimeout(resolve, 20));

beforeEach(() => values.clear());

test('an unused app exports the formats without settings', async () => {
  const exported = await collectSettings();

  assert.equal(exported.version, SETTINGS_SCHEMA_VERSION);
  assert.equal(exported.selectedFormat, null);
  assert.deepEqual(exported.settings, {});
  assert.deepEqual(Object.keys(exported.formats), ['webp', 'avif', 'pngx']);
  assert.deepEqual(JSON.parse(JSON.stringify(exported.formats.webp)), { profiles: {} });
});

test('settings, format settings and profiles are exported', async () => {
  const webp = getFormat('webp');

  await saveSelectedFormatId('avif');
  await saveFormatConfig(webp, { ...webp.getDefaultOptions(), quality: 42 });
  await Storage.setItem('settings', { createZip: true, outputDirectoryPath: '/images' });
  await Storage.setItem('colopresso_ui_theme', 'dark');
  await Storage.setItem('colopresso_ui_language', 'ja-jp');
  await Storage.setItem('profiles_webp', { 'My profile': { ...webp.getDefaultOptions(), method: '3', _formatId: 'webp', _schemaVersion: SETTINGS_SCHEMA_VERSION } });

  const exported = await collectSettings();

  assert.equal(exported.selectedFormat, 'avif');
  assert.equal(exported.theme, 'dark');
  assert.equal(exported.language, 'ja-jp');
  assert.deepEqual(exported.settings, { createZip: true, outputDirectoryPath: '/images' });
  assert.deepEqual(exported.formats.webp.config, { ...webp.getDefaultOptions(), quality: 42 });
  // Values that were stored as text get the type of the field, and the internal keys are left out.
  assert.deepEqual(exported.formats.webp.profiles, { 'My profile': { ...webp.getDefaultOptions(), method: 3 } });
});

test('data the app would ignore is not exported', async () => {
  const options = getFormat('webp').getDefaultOptions();

  await Storage.setItem('currentConfig_webp', { ...options, _schemaVersion: SETTINGS_SCHEMA_VERSION - 1 });
  await Storage.setItem('profiles_webp', { old: { ...options, _schemaVersion: SETTINGS_SCHEMA_VERSION - 1 }, broken: 'text' });
  await Storage.setItem('profiles_avif', { quality: 10, _formatId: 'avif' });

  const exported = await collectSettings();

  assert.equal(exported.formats.webp.config, undefined);
  assert.deepEqual(exported.formats.webp.profiles, {});
  assert.deepEqual(exported.formats.avif.profiles, {});
});

test('the file follows every change and ends with the last one', async () => {
  const written = [];
  let active = 0;
  const stop = startSettingsExport(async (settings) => {
    active += 1;
    assert.equal(active, 1, 'two writes ran at the same time');
    await new Promise((resolve) => setTimeout(resolve, 2));
    written.push(settings);
    active -= 1;
    return { success: true };
  });

  await settle();
  assert.equal(written.length, 1, 'the settings are exported at the start');

  for (let threads = 1; threads <= 5; threads += 1) {
    await Storage.setItem('settings', { conversionThreads: threads });
  }
  await settle();
  assert.deepEqual(written.at(-1).settings, { conversionThreads: 5 });

  await Storage.clear();
  await settle();
  assert.deepEqual(written.at(-1).settings, {}, 'a reset removes the exported settings');

  const count = written.length;
  stop();
  await Storage.setItem('settings', { conversionThreads: 1 });
  await settle();
  assert.equal(written.length, count);
});

test('a failed export does not stop later ones', async (context) => {
  const warn = context.mock.method(console, 'warn', () => undefined);
  let calls = 0;
  const stop = startSettingsExport(async () => {
    calls += 1;
    if (calls === 1) {
      throw new Error('disk full');
    }
    return { success: true };
  });

  await settle();
  await Storage.setItem('settings', {});
  await settle();
  stop();

  assert.equal(calls, 2);
  assert.equal(warn.mock.callCount(), 1);
});
