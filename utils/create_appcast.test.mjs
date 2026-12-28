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
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';

import { createAppcast, formatReleaseNotes } from './create_appcast.mjs';

const BODY = `<!-- Release notes generated using configuration in .github/release.yml at main -->

## What's Changed\r
* Fix <b> & "quotes" by @someone in https://github.com/colopl/colopresso/pull/367\r
* See [the issue](https://github.com/colopl/colopresso/issues/12)


**Full Changelog**: https://github.com/colopl/colopresso/compare/v15.0.1...v15.0.2`;

async function withRelease(run) {
  const directory = await mkdtemp(join(tmpdir(), 'appcast-'));
  const { publicKey, privateKey } = generateKeyPairSync('ed25519');

  try {
    const archive = join(directory, 'colopresso.zip');
    const notes = join(directory, 'notes.md');
    await Promise.all([writeFile(archive, 'archive'), writeFile(notes, BODY)]);
    await run({
      publicKey,
      options: {
        version: '16.0.0',
        os: 'macos',
        archive,
        url: 'https://example.com/colopresso.zip?a=1&b=2',
        notes,
        releaseUrl: 'https://example.com/releases/16.0.0',
        output: join(directory, 'appcast.xml'),
        privateKey: Buffer.from(privateKey.export({ format: 'jwk' }).d, 'base64url').toString('base64'),
        releaseDate: new Date('2026-12-28T00:00:00Z'),
      },
    });
  } finally {
    await rm(directory, { recursive: true, force: true });
  }
}

test('release notes look like the release page', () => {
  assert.equal(
    formatReleaseNotes(BODY),
    `## What's Changed
* Fix <b> & "quotes" by @someone in [#367](https://github.com/colopl/colopresso/pull/367)
* See [the issue](https://github.com/colopl/colopresso/issues/12)

**Full Changelog**: [v15.0.1...v15.0.2](https://github.com/colopl/colopresso/compare/v15.0.1...v15.0.2)`
  );
});

test('links to a part of a pull request stay as they are', () => {
  const url = 'https://github.com/colopl/colopresso/pull/367/files';
  assert.equal(formatReleaseNotes(url), url);
});

test('the appcast holds the escaped notes and a valid signature', () =>
  withRelease(async ({ publicKey, options }) => {
    const appcast = await createAppcast({ ...options, minimumSystemVersion: '15.0' });

    assert.equal(await readFile(options.output, 'utf8'), appcast);
    assert.match(appcast, /<sparkle:version>16\.0\.0<\/sparkle:version>/);
    assert.match(appcast, /<sparkle:minimumSystemVersion>15\.0<\/sparkle:minimumSystemVersion>/);
    assert.match(appcast, /<pubDate>Mon, 28 Dec 2026 00:00:00 GMT<\/pubDate>/);
    assert.match(appcast, /<description sparkle:format="markdown">## What's Changed\n\* Fix &lt;b&gt; &amp; &quot;quotes&quot; by/);
    assert.match(appcast, /url="https:\/\/example\.com\/colopresso\.zip\?a=1&amp;b=2" length="7"/);
    assert.match(appcast, /sparkle:os="macos"/);
    assert.ok(verify(null, Buffer.from('archive'), publicKey, Buffer.from(/edSignature="([^"]+)"/.exec(appcast)[1], 'base64')));
  }));

test('a release without a text has no description', () =>
  withRelease(async ({ options }) => {
    await writeFile(options.notes, '\n');
    assert.doesNotMatch(await createAppcast(options), /<description/);
  }));

test('invalid values are rejected', () =>
  withRelease(async ({ options }) => {
    await assert.rejects(createAppcast({ ...options, version: 'v16' }), /Invalid version/);
    await assert.rejects(createAppcast({ ...options, os: 'linux' }), /Invalid os/);
    await assert.rejects(createAppcast({ ...options, privateKey: undefined }), /UPDATE_PRIVATE_KEY/);
  }));
