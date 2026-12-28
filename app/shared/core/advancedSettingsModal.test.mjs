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
import { readFileSync } from 'node:fs';
import path from 'node:path';
import { after, test } from 'node:test';
import { createServer } from 'vite';

const server = await createServer({
  root: path.resolve(import.meta.dirname, '..'),
  configFile: false,
  appType: 'custom',
  logLevel: 'error',
  optimizeDeps: { noDiscovery: true },
  server: { middlewareMode: true, hmr: false, ws: false, watch: null },
});

after(() => server.close());

const { switchMaxColorsLossyType } = await server.ssrLoadModule('/core/advancedSettingsModal.ts');
const { ditherLevelToPercent, percentToDitherLevel, pngxFormat } = await server.ssrLoadModule('/formats/pngx.ts');
const { avifFormat } = await server.ssrLoadModule('/formats/avif.ts');

const PALETTE256 = '0';
const LIMITED_RGBA4444 = '1';
const REDUCED_RGBA32 = '2';

function openMaxColors(value, lossyType) {
  const input = { value, dataset: {} };
  switchMaxColorsLossyType(input, lossyType, false);

  return {
    input,
    select(nextType) {
      switchMaxColorsLossyType(input, nextType, true);
      return input.value;
    },
  };
}

test('max colors returns to the palette value after Reduced RGBA32', () => {
  for (const value of ['256', '64']) {
    const field = openMaxColors(value, PALETTE256);

    assert.equal(field.select(REDUCED_RGBA32), '1');
    assert.equal(field.select(PALETTE256), value);
  }
});

test('max colors is restored when Limited RGBA4444 is selected in between', () => {
  const field = openMaxColors('64', PALETTE256);

  assert.equal(field.select(REDUCED_RGBA32), '1');
  assert.equal(field.select(LIMITED_RGBA4444), '64');
  assert.equal(field.select(PALETTE256), '64');
});

test('max colors falls back to the default when only a Reduced RGBA32 value is known', () => {
  for (const value of ['1', '4096']) {
    assert.equal(openMaxColors(value, REDUCED_RGBA32).select(PALETTE256), '256');
  }

  assert.equal(openMaxColors('', PALETTE256).input.value, '256');
});

test('loading another configuration drops the kept palette value', () => {
  const field = openMaxColors('64', PALETTE256);
  field.select(REDUCED_RGBA32);

  field.input.value = '512';
  switchMaxColorsLossyType(field.input, REDUCED_RGBA32, false);

  assert.equal(field.input.value, '512');
  assert.equal(field.select(PALETTE256), '256');
});

test('every dither percentage survives saving, normalizing and loading', () => {
  for (let percent = 0; percent <= 100; percent += 1) {
    const stored = pngxFormat.normalizeOptions({ pngx_lossy_dither_level: percentToDitherLevel(percent) });
    const normalizedAgain = pngxFormat.normalizeOptions(stored);

    assert.equal(ditherLevelToPercent(stored.pngx_lossy_dither_level), percent);
    assert.deepEqual(normalizedAgain, stored);
  }
});

test('dither levels of older settings keep their meaning', () => {
  const expected = [
    [0, 0],
    [0.25, 25],
    [0.6, 60],
    [1, 100],
    ['1', 100],
    [2, 2],
    [60, 60],
    [100, 100],
    [-1, 60],
  ];

  for (const [saved, percent] of expected) {
    const normalized = pngxFormat.normalizeOptions({ pngx_lossy_dither_level: saved });

    assert.equal(ditherLevelToPercent(normalized.pngx_lossy_dither_level), percent, `saved=${saved}`);
  }
});

test('automatic dithering of Limited RGBA4444 is still stored as -1', () => {
  const normalized = pngxFormat.normalizeOptions({ pngx_lossy_type: 1, pngx_lossy_dither_auto: true, pngx_lossy_dither_level: 60 });

  assert.equal(normalized.pngx_lossy_dither_auto, true);
  assert.equal(normalized.pngx_lossy_dither_level, -1);
});

test('AVIF defaults match the macros of the library', () => {
  const header = readFileSync(path.resolve(import.meta.dirname, '../../../library/include/colopresso.h'), 'utf8');

  for (const [id, value] of Object.entries(avifFormat.getDefaultOptions())) {
    const macro = header.match(new RegExp(`#define COLOPRESSO_AVIF_DEFAULT_${id.toUpperCase()}\\s+(\\S+)`))?.[1];

    assert.ok(macro, `no macro for ${id}`);
    assert.equal(value, typeof value === 'boolean' ? macro === 'true' : Number.parseFloat(macro), id);
  }
});
