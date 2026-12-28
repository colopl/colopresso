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

const { applyConfigToModalFields, switchMaxColorsLossyType, updatePngxLossyMaxColorsState } = await server.ssrLoadModule('/core/advancedSettingsModal.ts');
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

// Stands in for the parts of the modal that the dither level depends on.
function openDither(config) {
  const createElement = () => ({
    value: '',
    checked: false,
    dataset: {},
    classList: { add() {}, remove() {}, toggle() {} },
    setAttribute() {},
    removeAttribute() {},
    dispatchEvent() {},
    querySelector: () => createElement(),
  });
  const type = createElement();
  const level = createElement();
  const auto = createElement();
  const elements = new Map([
    ['data-field-id=pngx_lossy_type', type],
    ['data-field-id=pngx_lossy_dither_level', level],
    ['data-field-id=pngx_lossy_dither_auto', auto],
    ['data-wrapper=pngx_lossy_dither_level', createElement()],
  ]);

  globalThis.document = {
    querySelector: (selector) => elements.get(selector.match(/\[(.+)\]$/)?.[1].replace(/['"]/g, '')) ?? null,
    querySelectorAll: () => [],
  };

  const load = (options) => {
    applyConfigToModalFields(pngxFormat, pngxFormat.normalizeOptions(options));
    return level.value;
  };
  load(config);

  return {
    level,
    auto,
    load,
    select(lossyType) {
      type.value = lossyType;
      updatePngxLossyMaxColorsState(true);
      return level.value;
    },
    setAuto(checked) {
      auto.checked = checked;
      updatePngxLossyMaxColorsState();
      return level.value;
    },
  };
}

const SAVED_AUTO = { pngx_lossy_type: 1, pngx_lossy_dither_auto: true, pngx_lossy_dither_level: -1 };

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

test('the dither level returns after Limited RGBA4444', () => {
  for (const level of [0, 35, 60, 100]) {
    const modal = openDither({ pngx_lossy_dither_level: level });

    assert.equal(modal.select(LIMITED_RGBA4444), '0');
    assert.equal(modal.auto.checked, true);
    assert.equal(modal.level.disabled, true);
    assert.equal(modal.select(PALETTE256), String(level));
    assert.equal(modal.auto.checked, false);
    assert.equal(modal.level.disabled, false);
  }
});

test('the dither level returns when Reduced RGBA32 is selected in between', () => {
  const before = openDither({ pngx_lossy_dither_level: 35 });
  assert.deepEqual([REDUCED_RGBA32, LIMITED_RGBA4444, PALETTE256].map(before.select), ['35', '0', '35']);

  const after = openDither({ pngx_lossy_dither_level: 35 });
  assert.deepEqual([LIMITED_RGBA4444, REDUCED_RGBA32, PALETTE256].map(after.select), ['0', '35', '35']);
});

test('the dither level returns when automatic dithering is turned off', () => {
  const modal = openDither({ pngx_lossy_dither_level: 35 });
  modal.select(LIMITED_RGBA4444);

  assert.deepEqual([false, true, false].map(modal.setAuto), ['35', '0', '35']);

  modal.level.value = '20';
  assert.deepEqual([PALETTE256, LIMITED_RGBA4444, PALETTE256].map(modal.select), ['20', '0', '20']);
});

test('settings saved with automatic dithering fall back to the default level', () => {
  assert.equal(openDither(SAVED_AUTO).setAuto(false), '60');
  assert.equal(openDither(SAVED_AUTO).select(PALETTE256), '60');
});

test('a reset or another configuration drops the kept dither level', () => {
  const modal = openDither({ pngx_lossy_dither_level: 35 });

  modal.select(LIMITED_RGBA4444);
  assert.equal(modal.load(pngxFormat.getDefaultOptions()), '60');
  assert.deepEqual([LIMITED_RGBA4444, PALETTE256].map(modal.select), ['0', '60']);

  modal.select(LIMITED_RGBA4444);
  assert.equal(modal.load({ pngx_lossy_dither_level: 45 }), '45');

  modal.select(LIMITED_RGBA4444);
  modal.load(SAVED_AUTO);
  assert.equal(modal.select(PALETTE256), '60');
});

test('AVIF defaults match the macros of the library', () => {
  const header = readFileSync(path.resolve(import.meta.dirname, '../../../library/include/colopresso.h'), 'utf8');

  for (const [id, value] of Object.entries(avifFormat.getDefaultOptions())) {
    const macro = header.match(new RegExp(`#define COLOPRESSO_AVIF_DEFAULT_${id.toUpperCase()}\\s+(\\S+)`))?.[1];

    assert.ok(macro, `no macro for ${id}`);
    assert.equal(value, typeof value === 'boolean' ? macro === 'true' : Number.parseFloat(macro), id);
  }
});
