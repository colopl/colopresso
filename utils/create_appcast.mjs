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

// Creates the appcast that Sparkle (macOS) and NetSparkle (Windows) read. The body of the GitHub release
// is embedded, so the update windows show the contents of the release.

import { realpathSync } from 'node:fs';
import { readFile, writeFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { createPrivateKey, sign } from 'node:crypto';
import { fileURLToPath } from 'node:url';

const REQUIRED_OPTIONS = ['version', 'os', 'archive', 'url', 'notes', 'release-url', 'output'];
const PKCS8_ED25519_PREFIX = Buffer.from('302e020100300506032b657004220420', 'hex');

export function parseArguments(argumentsList, requiredOptions) {
  const options = {};

  for (let index = 0; index < argumentsList.length; index += 2) {
    const option = argumentsList[index];
    const value = argumentsList[index + 1];

    if (!option?.startsWith('--') || value === undefined) {
      throw new Error(`Invalid argument near ${option ?? '(end of arguments)'}`);
    }
    options[option.slice(2)] = value;
  }

  for (const required of requiredOptions) {
    if (!options[required]) {
      throw new Error(`Missing required option --${required}`);
    }
  }

  return options;
}

function escapeXml(value) {
  return value.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
}

// The key is the base64 text of the 32-byte seed, as `generate_keys -x` of Sparkle writes it.
export function readPrivateKey(text) {
  const seed = Buffer.from((text ?? '').trim(), 'base64');

  if (seed.length !== 32) {
    throw new Error('UPDATE_PRIVATE_KEY must be the base64 text of a 32-byte Ed25519 seed');
  }

  return createPrivateKey({ key: Buffer.concat([PKCS8_ED25519_PREFIX, seed]), format: 'der', type: 'pkcs8' });
}

// GitHub shortens its own links and hides comments on the release page. The update windows do not.
export function formatReleaseNotes(body) {
  return body
    .replaceAll('\r\n', '\n')
    .replaceAll(/<!--[\s\S]*?-->/g, '')
    .replaceAll(/(?<![(<["'`])https:\/\/github\.com\/[\w.-]+\/[\w.-]+\/(?:pull|issues)\/(\d+)(?![\w/#?])/g, (url, number) => `[#${number}](${url})`)
    .replaceAll(/(?<![(<["'`])https:\/\/github\.com\/[\w.-]+\/[\w.-]+\/compare\/([\w.-]+\.\.\.[\w.-]*\w)/g, (url, range) => `[${range}](${url})`)
    .replaceAll(/\n{3,}/g, '\n\n')
    .trim();
}

export async function createAppcast({ version, os, archive, url, notes, releaseUrl, output, privateKey, minimumSystemVersion, releaseDate = new Date() }) {
  if (!/^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$/.test(version)) {
    throw new Error(`Invalid version: ${version}`);
  }
  if (os !== 'macos' && os !== 'windows') {
    throw new Error(`Invalid os: ${os}`);
  }

  const key = readPrivateKey(privateKey);
  const [content, body] = await Promise.all([readFile(archive), readFile(notes, 'utf8')]);
  const description = formatReleaseNotes(body);
  const attributes = {
    url,
    length: String(content.length),
    type: 'application/octet-stream',
    'sparkle:os': os,
    'sparkle:edSignature': sign(null, content, key).toString('base64'),
  };
  const lines = [
    '<?xml version="1.0" encoding="utf-8"?>',
    '<rss version="2.0" xmlns:sparkle="http://www.andymatuschak.org/xml-namespaces/sparkle">',
    '  <channel>',
    '    <title>colopresso</title>',
    '    <item>',
    `      <title>${escapeXml(version)}</title>`,
    `      <link>${escapeXml(releaseUrl)}</link>`,
    `      <pubDate>${releaseDate.toUTCString()}</pubDate>`,
    `      <sparkle:version>${escapeXml(version)}</sparkle:version>`,
    `      <sparkle:shortVersionString>${escapeXml(version)}</sparkle:shortVersionString>`,
  ];

  if (minimumSystemVersion) {
    lines.push(`      <sparkle:minimumSystemVersion>${escapeXml(minimumSystemVersion)}</sparkle:minimumSystemVersion>`);
  }
  if (description) {
    lines.push(`      <description sparkle:format="markdown">${escapeXml(description)}</description>`);
  }
  lines.push(
    `      <enclosure ${Object.entries(attributes)
      .map(([name, value]) => `${name}="${escapeXml(value)}"`)
      .join(' ')} />`,
    '    </item>',
    '  </channel>',
    '</rss>'
  );

  const appcast = `${lines.join('\n')}\n`;
  await writeFile(output, appcast, 'utf8');

  return appcast;
}

async function main() {
  const options = parseArguments(process.argv.slice(2), REQUIRED_OPTIONS);
  await createAppcast({
    ...options,
    releaseUrl: options['release-url'],
    minimumSystemVersion: options['minimum-system-version'],
    privateKey: process.env.UPDATE_PRIVATE_KEY,
  });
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
