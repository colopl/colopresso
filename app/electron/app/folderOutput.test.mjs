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
import { mkdtemp, readdir, readFile, rename, rm, unlink, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { after, test } from 'node:test';
import { createServer } from 'vite';

const server = await createServer({
  root: path.resolve(import.meta.dirname, '../..'),
  configFile: false,
  appType: 'custom',
  logLevel: 'error',
  optimizeDeps: { noDiscovery: true },
  server: { middlewareMode: true, hmr: false, ws: false, watch: null },
});

after(() => server.close());

const { planFolderOutput } = await server.ssrLoadModule('/electron/app/folderOutput.ts');
const { getFormat } = await server.ssrLoadModule('/shared/formats/index.ts');

test('results go next to the originals', () => {
  assert.deepEqual(planFolderOutput('/in/a.png', getFormat('webp'), false), { outputPath: '/in/a.webp', deletesOriginal: false });
  assert.deepEqual(planFolderOutput('/in/a.PNG', getFormat('avif'), false), { outputPath: '/in/a.avif', deletesOriginal: false });
  assert.deepEqual(planFolderOutput('/in/a.PNG', getFormat('pngx'), false), { outputPath: '/in/a_optimized.png', deletesOriginal: false });
});

test('other formats delete the original', () => {
  assert.deepEqual(planFolderOutput('/in/a.png', getFormat('webp'), true), { outputPath: '/in/a.webp', deletesOriginal: true });
  assert.deepEqual(planFolderOutput('C:\\in\\a.PNG', getFormat('avif'), true), { outputPath: 'C:\\in\\a.avif', deletesOriginal: true });
});

test('an optimized PNG replaces its original whatever the case of the extension is', () => {
  for (const name of ['/in/a.png', '/in/a.PNG', 'C:\\in\\a.Png']) {
    assert.deepEqual(planFolderOutput(name, getFormat('pngx'), true), { outputPath: name, deletesOriginal: false });
  }
});

test('the result of image.PNG is still there after the original was replaced', async () => {
  const directory = await mkdtemp(path.join(tmpdir(), 'folder-output-'));

  try {
    const original = path.join(directory, 'image.PNG');
    await writeFile(original, 'original');

    // The steps of the main process: write to a temporary file, rename it, and delete the original.
    const { outputPath, deletesOriginal } = planFolderOutput(original, getFormat('pngx'), true);
    await writeFile(`${outputPath}.tmp`, 'result');
    await rename(`${outputPath}.tmp`, outputPath);
    if (deletesOriginal) {
      await unlink(original);
    }

    assert.deepEqual(await readdir(directory), ['image.PNG']);
    assert.equal(await readFile(original, 'utf8'), 'result');
  } finally {
    await rm(directory, { recursive: true, force: true });
  }
});
