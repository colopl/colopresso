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
import { generateKeyPairSync, verify } from 'node:crypto';
import { mkdtemp, readdir, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { basename, join } from 'node:path';
import test from 'node:test';

import { createReleaseAppcasts } from './create_release_appcasts.mjs';

const FILES = ['colopresso_macos_gui_arm64.zip', 'colopresso_macos_gui_x64.zip', 'colopresso_windows_gui_arm64.exe', 'colopresso_windows_gui_x64.exe'];
const toBase64 = (value) => Buffer.from(value, 'base64url').toString('base64');

async function withRelease(run) {
  const directory = await mkdtemp(join(tmpdir(), 'release-appcasts-'));
  const { publicKey, privateKey } = generateKeyPairSync('ed25519');
  const notes = join(directory, 'notes.md');

  try {
    await Promise.all([writeFile(notes, "## What's Changed"), ...FILES.map((file) => writeFile(join(directory, file), file))]);
    await run({
      publicKey,
      options: {
        version: '16.0.0',
        tag: 'v16.0.0',
        repository: 'colopl/colopresso',
        assets: directory,
        notes,
        output: directory,
        minimumMacos: '15.0',
        privateKey: toBase64(privateKey.export({ format: 'jwk' }).d),
        publicKey: toBase64(publicKey.export({ format: 'jwk' }).x),
      },
    });
  } finally {
    await rm(directory, { recursive: true, force: true });
  }
}

test('every system and architecture gets an appcast for its own file', () =>
  withRelease(async ({ publicKey, options }) => {
    const files = await createReleaseAppcasts(options);

    assert.deepEqual(
      files.map((file) => basename(file)),
      ['appcast-macos-arm64.xml', 'appcast-macos-x64.xml', 'appcast-windows-arm64.xml', 'appcast-windows-x64.xml']
    );
    for (const [index, file] of files.entries()) {
      const appcast = await readFile(file, 'utf8');
      const signature = Buffer.from(/edSignature="([^"]+)"/.exec(appcast)[1], 'base64');

      assert.ok(appcast.includes(`url="https://github.com/colopl/colopresso/releases/download/v16.0.0/${FILES[index]}"`));
      assert.ok(appcast.includes('<link>https://github.com/colopl/colopresso/releases/tag/v16.0.0</link>'));
      assert.ok(appcast.includes("## What's Changed"));
      assert.equal(appcast.includes('<sparkle:minimumSystemVersion>15.0<'), index < 2);
      assert.ok(verify(null, Buffer.from(FILES[index]), publicKey, signature));
    }
  }));

test('a public key of another pair is rejected before anything is written', () =>
  withRelease(async ({ options }) => {
    const other = toBase64(generateKeyPairSync('ed25519').publicKey.export({ format: 'jwk' }).x);

    await assert.rejects(createReleaseAppcasts({ ...options, publicKey: other }), /does not belong/);
    await assert.rejects(createReleaseAppcasts({ ...options, publicKey: undefined }), /does not belong/);
    assert.deepEqual(
      (await readdir(options.output)).filter((file) => file.endsWith('.xml')),
      []
    );
  }));

test('a missing file of the release is an error', () =>
  withRelease(async ({ options }) => {
    await rm(join(options.assets, FILES[3]));
    await assert.rejects(createReleaseAppcasts(options), /ENOENT/);
  }));
