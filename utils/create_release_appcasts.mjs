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
// Creates the appcasts of a release, one for each system and architecture, from the files of the release.
// Usage: UPDATE_PRIVATE_KEY=... UPDATE_PUBLIC_KEY=... node create_release_appcasts.mjs --version 16.0.0 --tag v16.0.0
//   --repository owner/name --assets <directory> --notes <text of the release> --minimum-macos 15.0 --output <directory>

import { createPublicKey } from 'node:crypto';
import { realpathSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

import { createAppcast, parseArguments, readPrivateKey } from './create_appcast.mjs';

const ARCHIVES = [
  { os: 'macos', architecture: 'arm64', file: 'colopresso_macos_gui_arm64.zip' },
  { os: 'macos', architecture: 'x64', file: 'colopresso_macos_gui_x64.zip' },
  { os: 'windows', architecture: 'arm64', file: 'colopresso_windows_gui_arm64.exe' },
  { os: 'windows', architecture: 'x64', file: 'colopresso_windows_gui_x64.exe' },
];

export async function createReleaseAppcasts({ version, tag, repository, assets, notes, output, minimumMacos, privateKey, publicKey }) {
  // Apps with another key would reject every update, and nobody would notice until the next release.
  const { x } = createPublicKey(readPrivateKey(privateKey)).export({ format: 'jwk' });
  if (Buffer.from(x, 'base64url').toString('base64') !== (publicKey ?? '').trim()) {
    throw new Error('UPDATE_PUBLIC_KEY does not belong to UPDATE_PRIVATE_KEY');
  }

  const releaseUrl = `https://github.com/${repository}/releases`;
  const files = ARCHIVES.map(({ os, architecture }) => join(output, `appcast-${os}-${architecture}.xml`));
  await Promise.all(
    ARCHIVES.map(({ os, file }, index) =>
      createAppcast({
        version,
        os,
        archive: join(assets, file),
        url: `${releaseUrl}/download/${tag}/${file}`,
        notes,
        releaseUrl: `${releaseUrl}/tag/${tag}`,
        output: files[index],
        privateKey,
        minimumSystemVersion: os === 'macos' ? minimumMacos : undefined,
      })
    )
  );

  return files;
}

async function main() {
  const options = parseArguments(process.argv.slice(2), ['version', 'tag', 'repository', 'assets', 'notes', 'minimum-macos', 'output']);
  const files = await createReleaseAppcasts({
    ...options,
    minimumMacos: options['minimum-macos'],
    privateKey: process.env.UPDATE_PRIVATE_KEY,
    publicKey: process.env.UPDATE_PUBLIC_KEY,
  });
  console.log(files.join('\n'));
}

function isExecutedDirectly() {
  if (!process.argv[1]) {
    return false;
  }

  try {
    return realpathSync(resolve(process.argv[1])) === fileURLToPath(import.meta.url);
  } catch {
    return false;
  }
}

if (isExecutedDirectly()) {
  main().catch((error) => {
    console.error(error instanceof Error ? error.message : error);
    process.exitCode = 1;
  });
}
