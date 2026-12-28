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

import { FormatDefinition } from '../../shared/types';

export interface FolderOutput {
  outputPath: string;
  deletesOriginal: boolean;
}

/**
 * Decides where the result of a PNG in a folder goes, and whether the original is to be deleted afterwards.
 * An optimized PNG takes the place of its original if the originals are to be deleted.
 */
export function planFolderOutput(filePath: string, format: Pick<FormatDefinition, 'id' | 'outputExtension'>, deleteOriginals: boolean): FolderOutput {
  if (format.id === 'pngx' && !deleteOriginals) {
    return { outputPath: filePath.replace(/\.png$/i, '_optimized.png'), deletesOriginal: false };
  }

  const outputPath = filePath.replace(/\.png$/i, `.${format.outputExtension}`);

  // image.PNG and image.png are the same file on macOS and Windows, so deleting the original would delete the result.
  if (outputPath.toLowerCase() === filePath.toLowerCase()) {
    return { outputPath: filePath, deletesOriginal: false };
  }

  return { outputPath, deletesOriginal: deleteOriginals };
}
