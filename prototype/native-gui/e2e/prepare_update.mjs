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

// Prepares a directory that a local HTTP server offers to the update scenarios: a new key pair, the appcasts
// of both systems and their archive. The apps under test must be built with the content of public-key.txt.
// Called again for the same directory with a real archive, it keeps the keys, because the app knows them already.
// Usage: node prepare_update.mjs <directory> <base URL> [archive]

import { generateKeyPairSync } from 'node:crypto';
import { existsSync } from 'node:fs';
import { copyFile, mkdir, readFile, writeFile } from 'node:fs/promises';
import { basename, join } from 'node:path';
import { fileURLToPath } from 'node:url';

import { createAppcast } from '../../../utils/create_appcast.mjs';

const [directory, baseUrl, archive] = process.argv.slice(2);
if (!directory || !baseUrl) {
  throw new Error('Usage: node prepare_update.mjs <directory> <base URL> [archive]');
}

const toBase64 = (value) => Buffer.from(value, 'base64url').toString('base64');
const privateKeyFile = join(directory, 'private-key.txt');
const name = archive ? basename(archive) : 'update.zip';
const file = join(directory, name);

await mkdir(directory, { recursive: true });
await (archive ? copyFile(archive, file) : writeFile(file, 'not a real update'));
if (!existsSync(privateKeyFile)) {
  const { publicKey, privateKey } = generateKeyPairSync('ed25519');

  await writeFile(join(directory, 'public-key.txt'), toBase64(publicKey.export({ format: 'jwk' }).x));
  await writeFile(privateKeyFile, toBase64(privateKey.export({ format: 'jwk' }).d));
}

const privateKey = await readFile(privateKeyFile, 'utf8');
for (const os of ['macos', 'windows']) {
  await createAppcast({
    version: '99.0.0',
    os,
    archive: file,
    url: `${baseUrl}/${name}`,
    notes: fileURLToPath(new URL('release_notes.md', import.meta.url)),
    releaseUrl: 'https://github.com/colopl/colopresso/releases',
    output: join(directory, `appcast-${os}.xml`),
    privateKey,
  });
}
