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

// Offers the directory of prepare_update.mjs on this machine only. The server of Python looks up a host name
// when it starts, and macOS 15 then asks on top of the app whether Python may find devices on local networks.
// Usage: node serve_update.mjs <directory> <base URL>

import { readFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { basename, join } from 'node:path';

const [directory, baseUrl] = process.argv.slice(2);
if (!directory || !baseUrl) {
  throw new Error('Usage: node serve_update.mjs <directory> <base URL>');
}

const { hostname, port } = new URL(baseUrl);
createServer(async (request, response) => {
  try {
    const content = await readFile(join(directory, basename(new URL(request.url, baseUrl).pathname)));
    response.writeHead(200, { 'Content-Length': content.length }).end(content);
  } catch {
    response.writeHead(404).end();
  }
}).listen(Number(port), hostname);
